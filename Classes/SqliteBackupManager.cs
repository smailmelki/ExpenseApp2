#if ANDROID || IOS || MACCATALYST || WINDOWS
using CommunityToolkit.Maui.Storage;
#endif
using System.Diagnostics;
using ExpenseApp.Classes;
using ExpenseApp.Models;
using Microsoft.Data.Sqlite;

public record BackupMetadata(string AppVersion, string SchemaVersion, DateTime BackupDateUtc);

public record BackupOperationResult(bool Success, string? FilePath, string Message, BackupMetadata? Metadata = null);

public record WalCheckpointResult(bool Success, int Busy, int LogPages, int CheckpointedPages, string? ErrorMessage = null);

public sealed class RestoreTestHooks
{
    public Action? AfterTempChecks { get; init; }
    public Action? BeforeSafetyBackup { get; init; }
    public Action? BeforeLiveReplace { get; init; }
    public Action? BeforePostRestoreVerify { get; init; }
    public Action? BeforeSafetyRollback { get; init; }
}

public static class SqliteBackupManager
{
#if ANDROID || IOS || MACCATALYST || WINDOWS
    public static async Task<string?> PickBackupFileAsync()
    {
        try
        {
            var result = await FilePicker.PickAsync(new PickOptions
            {
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    { DevicePlatform.WinUI, new[] { ".db" } },
                    { DevicePlatform.Android, new[] { "*/*" } },
                    { DevicePlatform.iOS, new[] { "public.data" } },
                    { DevicePlatform.MacCatalyst, new[] { "public.data" } }
                }),
                PickerTitle = "اختر ملف النسخة الاحتياطية",
            });

            return result?.FullPath;
        }
        catch
        {
            return null;
        }
    }

    public static async Task<string?> PickBackupFolderAsync()
    {
        try
        {
            var result = await FolderPicker.PickAsync(CancellationToken.None);
            return result?.Folder?.Path;
        }
        catch
        {
            return null;
        }
    }
#endif

    /// <summary>
    /// يولد مساراً فريداً للنسخة الاحتياطية لتجنب الكتابة فوق ملفات موجودة.
    /// </summary>
    public static string GetUniqueBackupFilePath(string folderPath, DateTime? now = null)
    {
        DateTime timestamp = now ?? DateTime.Now;
        string baseName = $"backup_Exp_{timestamp:yyyyMMdd_HHmmss}";
        string candidate = Path.Combine(folderPath, $"{baseName}.db");
        int counter = 1;

        while (File.Exists(candidate))
        {
            candidate = Path.Combine(folderPath, $"{baseName}_{counter}.db");
            counter++;
        }

        return candidate;
    }

    /// <summary>
    /// ينشئ نسخة احتياطية متسقة عبر SQLite Backup API فقط، مع فحص السلامة وإمكانية الفتح والاستعلام قبل الاعتماد.
    /// </summary>
    public static Task<BackupOperationResult> CreateBackupAsync(
        string sourceDbPath,
        string destinationFilePath,
        string appVersion,
        string schemaVersion)
    {
        return Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(sourceDbPath) || !File.Exists(sourceDbPath))
                return new BackupOperationResult(false, null, "لم يتم العثور على قاعدة البيانات الأصلية.");

            if (string.IsNullOrWhiteSpace(destinationFilePath))
                return new BackupOperationResult(false, null, "مسار حفظ النسخة الاحتياطية غير صالح.");

            string? backupDir = Path.GetDirectoryName(destinationFilePath);
            if (!string.IsNullOrEmpty(backupDir) && !Directory.Exists(backupDir))
                Directory.CreateDirectory(backupDir);

            string tempFile = Path.Combine(
                Path.GetTempPath(),
                $"expense_backup_{Guid.NewGuid():N}.db");
            string destStagingFile = $"{destinationFilePath}.{Guid.NewGuid():N}.tmp";

            try
            {
                SqliteConnection.ClearAllPools();

                using (var sourceConn = new SqliteConnection($"Data Source={sourceDbPath};Mode=ReadOnly;Pooling=False"))
                using (var tempConn = new SqliteConnection($"Data Source={tempFile};Mode=ReadWriteCreate;Pooling=False"))
                {
                    sourceConn.Open();
                    tempConn.Open();
                    sourceConn.BackupDatabase(tempConn);
                }

                var metadata = new BackupMetadata(appVersion, schemaVersion, DateTime.UtcNow);
                WriteBackupMetadata(tempFile, metadata);

                var checkpoint = CheckpointAndTruncateWal(tempFile);
                if (!checkpoint.Success)
                    return new BackupOperationResult(false, null, checkpoint.ErrorMessage ?? "فشل إكمال معالجة WAL للنسخة الاحتياطية.");

                if (!SchemaComparer.ValidateBackupSchema(tempFile, out string? integrityError))
                    return new BackupOperationResult(false, null, integrityError ?? "فشل التحقق من سلامة النسخة الاحتياطية.");

                if (!CanOpenAndQueryDatabase(tempFile, out string? queryError))
                    return new BackupOperationResult(false, null, queryError ?? "تعذر فتح النسخة الاحتياطية أو قراءة جداولها.");

                SqliteConnection.ClearAllPools();
                File.Copy(tempFile, destStagingFile, overwrite: true);
                File.Move(destStagingFile, destinationFilePath, overwrite: true);

                return new BackupOperationResult(true, destinationFilePath, "تم إنشاء النسخة الاحتياطية والتحقق من سلامتها بنجاح.", metadata);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CreateBackupAsync failed: {ex}");
                return new BackupOperationResult(false, null, $"فشل إنشاء النسخة الاحتياطية: {ex.Message}");
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                TryDeleteFile(tempFile);
                TryDeleteFile(tempFile + "-wal");
                TryDeleteFile(tempFile + "-shm");
                TryDeleteFile(destStagingFile);
            }
        });
    }

    /// <summary>
    /// يستعيد نسخة احتياطية وفق تسلسل آمن صارم مع نسخة أمان عبر SQLite Backup API ورجوع موثوق عند الفشل.
    /// </summary>
    public static Task<BackupOperationResult> RestoreBackupAsync(
        string backupFilePath,
        string targetDbPath,
        RestoreTestHooks? hooks = null)
    {
        return Task.Run(() =>
        {
            // 1. التحقق من وجود ملف النسخة الاحتياطية
            if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath) || new FileInfo(backupFilePath).Length == 0)
                return new BackupOperationResult(false, null, "ملف النسخة الاحتياطية غير موجود أو فارغ.");

            if (string.IsNullOrWhiteSpace(targetDbPath))
                return new BackupOperationResult(false, null, "مسار قاعدة البيانات المستهدفة غير صالح.");

            string tempRestorePath = Path.Combine(
                Path.GetTempPath(),
                $"expense_restore_{Guid.NewGuid():N}.db");

            string? autoSafetyBackupPath = null;
            bool replacementStarted = false;

            try
            {
                // 2. التأكد من إمكانية فتحه باعتباره قاعدة SQLite
                if (!CanOpenAsSqliteDatabase(backupFilePath, out string? openError))
                    return new BackupOperationResult(false, null, openError ?? "الملف المحدد ليس قاعدة بيانات SQLite صالحة.");

                // 3. تنفيذ PRAGMA integrity_check
                if (!SchemaComparer.CheckDatabaseIntegrity(backupFilePath, out string? integrityError))
                    return new BackupOperationResult(false, null, integrityError ?? "فشل فحص سلامة ملف النسخة الاحتياطية.");

                // 4. التحقق من توافق بنية الجداول والمخطط مع التطبيق
                if (!SchemaComparer.ValidateBackupSchema(backupFilePath, out string? schemaError))
                    return new BackupOperationResult(false, null, schemaError ?? "بنية النسخة الاحتياطية غير متوافقة مع التطبيق.");

                // 5. استعادة النسخة إلى ملف قاعدة بيانات مؤقت عبر SQLite Backup API
                SqliteConnection.ClearAllPools();
                using (var backupSourceConn = new SqliteConnection($"Data Source={backupFilePath};Mode=ReadOnly;Pooling=False"))
                using (var tempDestConn = new SqliteConnection($"Data Source={tempRestorePath};Mode=ReadWriteCreate;Pooling=False"))
                {
                    backupSourceConn.Open();
                    tempDestConn.Open();
                    backupSourceConn.BackupDatabase(tempDestConn);
                }

                // 6. تشغيل الفحوص اللازمة على قاعدة البيانات المستعادة المؤقتة
                DatabaseInitializer.Initialize(tempRestorePath);
                var tempCheckpoint = CheckpointAndTruncateWal(tempRestorePath);
                if (!tempCheckpoint.Success)
                    return new BackupOperationResult(false, null, tempCheckpoint.ErrorMessage ?? "فشل إكمال معالجة WAL للنسخة المؤقتة.");

                if (!SchemaComparer.CheckDatabaseIntegrity(tempRestorePath, out string? postUpgradeError))
                    return new BackupOperationResult(false, null, postUpgradeError ?? "فشل التحقق من سلامة النسخة بعد الترقية.");

                if (!CanOpenAndQueryDatabase(tempRestorePath, out string? tempQueryError))
                    return new BackupOperationResult(false, null, tempQueryError ?? "تعذر قراءة البيانات من النسخة المستعادة.");

                hooks?.AfterTempChecks?.Invoke();

                var metadata = ReadBackupMetadata(tempRestorePath);

                // 7 & 8. إنشاء نسخة أمان من قاعدة البيانات الحالية باستخدام SQLite Backup API؛ وإذا فشلت، أوقف الاستعادة فوراً
                SqliteConnection.ClearAllPools();
                if (File.Exists(targetDbPath) && new FileInfo(targetDbPath).Length > 0)
                {
                    string targetDir = Path.GetDirectoryName(targetDbPath) ?? Path.GetTempPath();
                    autoSafetyBackupPath = Path.Combine(targetDir, $"ExpenseDB_auto_before_restore_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.bak");

                    try
                    {
                        hooks?.BeforeSafetyBackup?.Invoke();

                        using var currentConn = new SqliteConnection($"Data Source={targetDbPath};Mode=ReadOnly;Pooling=False");
                        using var safetyConn = new SqliteConnection($"Data Source={autoSafetyBackupPath};Mode=ReadWriteCreate;Pooling=False");
                        currentConn.Open();
                        safetyConn.Open();
                        currentConn.BackupDatabase(safetyConn);

                        var safetyCheckpoint = CheckpointAndTruncateWal(autoSafetyBackupPath);
                        if (!safetyCheckpoint.Success)
                            throw new InvalidOperationException(safetyCheckpoint.ErrorMessage ?? "فشل معالجة WAL لنسخة الأمان.");
                        if (!SchemaComparer.CheckDatabaseIntegrity(autoSafetyBackupPath, out string? safetyError))
                            throw new InvalidOperationException(safetyError ?? "فشل التحقق من سلامة نسخة الأمان.");
                    }
                    catch (Exception safetyEx)
                    {
                        Debug.WriteLine($"Safety backup failed; aborting restore: {safetyEx}");
                        TryDeleteFile(autoSafetyBackupPath);
                        TryDeleteFile(autoSafetyBackupPath + "-wal");
                        TryDeleteFile(autoSafetyBackupPath + "-shm");
                        return new BackupOperationResult(false, null, "تعذر إنشاء نسخة أمان موثوقة قبل الاستبدال، لذلك تم إيقاف الاستعادة للحفاظ على بياناتك الحالية.");
                    }
                }

                // 9 & 10. إغلاق الاتصالات واستبدال قاعدة البيانات الحالية بطريقة آمنة مع مراعاة WAL وSHM
                replacementStarted = true;
                SqliteConnection.ClearAllPools();
                hooks?.BeforeLiveReplace?.Invoke();

                TryDeleteFile(targetDbPath + "-wal");
                TryDeleteFile(targetDbPath + "-shm");

                using (var restoredConn = new SqliteConnection($"Data Source={tempRestorePath};Mode=ReadOnly;Pooling=False"))
                using (var liveConn = new SqliteConnection($"Data Source={targetDbPath};Mode=ReadWriteCreate;Pooling=False"))
                {
                    restoredConn.Open();
                    liveConn.Open();
                    restoredConn.BackupDatabase(liveConn);
                }

                // 11. إعادة تهيئة الاتصال والتحقق النهائي من سلامة قاعدة البيانات الحية
                SqliteConnection.ClearAllPools();
                hooks?.BeforePostRestoreVerify?.Invoke();

                if (!SchemaComparer.CheckDatabaseIntegrity(targetDbPath, out string? liveError) ||
                    !CanOpenAndQueryDatabase(targetDbPath, out liveError))
                {
                    return HandleFailedLiveReplacement(
                        autoSafetyBackupPath,
                        targetDbPath,
                        liveError ?? "فشل التحقق النهائي بعد الاستعادة.",
                        hooks);
                }

                SqliteConnection.ClearAllPools();
                var liveCheckpoint = CheckpointAndTruncateWal(targetDbPath);
                if (!liveCheckpoint.Success)
                {
                    return HandleFailedLiveReplacement(
                        autoSafetyBackupPath,
                        targetDbPath,
                        liveCheckpoint.ErrorMessage ?? "فشل إكمال معالجة WAL بعد الاستعادة.",
                        hooks);
                }
                SqliteConnection.ClearAllPools();

                return new BackupOperationResult(true, targetDbPath, "تمت استعادة النسخة الاحتياطية بنجاح.", metadata);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"RestoreBackupAsync failed: {ex}");
                if (replacementStarted && !string.IsNullOrEmpty(autoSafetyBackupPath))
                {
                    return HandleFailedLiveReplacement(
                        autoSafetyBackupPath,
                        targetDbPath,
                        $"فشلت عملية الاستعادة: {ex.Message}",
                        hooks);
                }

                return new BackupOperationResult(false, null, "تعذر إكمال استعادة النسخة الاحتياطية، وبقيت قاعدة البيانات الحالية دون تغيير.");
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                TryDeleteFile(tempRestorePath);
                TryDeleteFile(tempRestorePath + "-wal");
                TryDeleteFile(tempRestorePath + "-shm");
            }
        });
    }

    private static BackupOperationResult HandleFailedLiveReplacement(
        string? autoSafetyBackupPath,
        string targetDbPath,
        string failureReason,
        RestoreTestHooks? hooks)
    {
        var (rollbackOk, rollbackError) = RestoreSafetyBackup(autoSafetyBackupPath, targetDbPath, hooks);
        if (rollbackOk)
        {
            return new BackupOperationResult(
                false,
                null,
                "فشلت عملية الاستعادة، وتم الرجوع إلى النسخة الآمنة السابقة بنجاح.");
        }

        Debug.WriteLine($"Critical rollback failure. Reason={failureReason}; RollbackError={rollbackError}; SafetyFile={autoSafetyBackupPath}");
        return new BackupOperationResult(
            false,
            null,
            $"فشلت عملية الاستعادة وتعذر الرجوع التلقائي للنسخة الآمنة؛ قاعدة البيانات تحتاج إلى تدخل يدوي. تم الاحتفاظ بملف الأمان: {Path.GetFileName(autoSafetyBackupPath)}");
    }

    private static (bool Success, string? ErrorMessage) RestoreSafetyBackup(
        string? safetyBackupPath,
        string targetDbPath,
        RestoreTestHooks? hooks)
    {
        if (string.IsNullOrEmpty(safetyBackupPath) || !File.Exists(safetyBackupPath))
            return (false, "ملف النسخة الآمنة غير موجود.");

        try
        {
            SqliteConnection.ClearAllPools();
            hooks?.BeforeSafetyRollback?.Invoke();

            TryDeleteFile(targetDbPath + "-wal");
            TryDeleteFile(targetDbPath + "-shm");

            using (var safetyConn = new SqliteConnection($"Data Source={safetyBackupPath};Mode=ReadOnly;Pooling=False"))
            using (var liveConn = new SqliteConnection($"Data Source={targetDbPath};Mode=ReadWriteCreate;Pooling=False"))
            {
                safetyConn.Open();
                liveConn.Open();
                safetyConn.BackupDatabase(liveConn);
            }

            SqliteConnection.ClearAllPools();

            if (!SchemaComparer.CheckDatabaseIntegrity(targetDbPath, out string? verifyError))
                return (false, verifyError ?? "فشل التحقق من سلامة قاعدة البيانات بعد الرجوع.");

            if (!CanOpenAndQueryDatabase(targetDbPath, out string? queryError))
                return (false, queryError ?? "تعذر قراءة قاعدة البيانات بعد الرجوع.");

            return (true, null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RestoreSafetyBackup failed: {ex}");
            return (false, ex.Message);
        }
    }

    private static bool CanOpenAsSqliteDatabase(string dbPath, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM sqlite_master;";
            _ = cmd.ExecuteScalar();
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"الملف ليس قاعدة بيانات SQLite صالحة: {ex.Message}";
            return false;
        }
    }

    private static bool CanOpenAndQueryDatabase(string dbPath, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var db = new DBContext(dbPath);
            _ = db.TreeItems.Count();
            _ = db.DetailItems.Count();
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"تعذر فتح قاعدة البيانات أو قراءة سجلاتها: {ex.Message}";
            return false;
        }
    }

    public static WalCheckpointResult CheckpointAndTruncateWal(string dbPath)
    {
        if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
            return new WalCheckpointResult(false, -1, -1, -1, "ملف قاعدة البيانات غير موجود لتنفيذ Checkpoint.");

        try
        {
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite;Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            using var reader = cmd.ExecuteReader();

            if (!reader.Read())
                return new WalCheckpointResult(false, -1, -1, -1, "لم تُرجع SQLite نتيجة من PRAGMA wal_checkpoint(TRUNCATE).");

            int busy = reader.GetInt32(0);
            int log = reader.GetInt32(1);
            int checkpointed = reader.GetInt32(2);

            if (busy != 0)
            {
                string msg = $"قاعدة البيانات مشغولة (busy={busy}, log={log}, checkpointed={checkpointed})؛ تعذر إكمال معالجة WAL.";
                Debug.WriteLine($"CheckpointAndTruncateWal busy for '{dbPath}': {msg}");
                return new WalCheckpointResult(false, busy, log, checkpointed, msg);
            }

            if (log >= 0 && checkpointed < log)
            {
                string msg = $"لم تتم معالجة جميع صفحات WAL (log={log}, checkpointed={checkpointed}).";
                Debug.WriteLine($"CheckpointAndTruncateWal incomplete for '{dbPath}': {msg}");
                return new WalCheckpointResult(false, busy, log, checkpointed, msg);
            }

            return new WalCheckpointResult(true, busy, log, checkpointed);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"CheckpointAndTruncateWal failed for '{dbPath}': {ex}");
            return new WalCheckpointResult(false, -1, -1, -1, $"فشل تنفيذ wal_checkpoint: {ex.Message}");
        }
    }

    private static void WriteBackupMetadata(string dbPath, BackupMetadata metadata)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite;Pooling=False");
        conn.Open();

        using var createCmd = conn.CreateCommand();
        createCmd.CommandText =
            """
            CREATE TABLE IF NOT EXISTS "__BackupMetadata" (
                "AppVersion" TEXT NOT NULL,
                "SchemaVersion" TEXT NOT NULL,
                "BackupDateUtc" TEXT NOT NULL
            );
            DELETE FROM "__BackupMetadata";
            """;
        createCmd.ExecuteNonQuery();

        using var insertCmd = conn.CreateCommand();
        insertCmd.CommandText =
            """
            INSERT INTO "__BackupMetadata" ("AppVersion", "SchemaVersion", "BackupDateUtc")
            VALUES ($appVer, $schemaVer, $dateUtc);
            """;
        insertCmd.Parameters.AddWithValue("$appVer", metadata.AppVersion);
        insertCmd.Parameters.AddWithValue("$schemaVer", metadata.SchemaVersion);
        insertCmd.Parameters.AddWithValue("$dateUtc", metadata.BackupDateUtc.ToString("O"));
        insertCmd.ExecuteNonQuery();
    }

    public static BackupMetadata? ReadBackupMetadata(string dbPath)
    {
        try
        {
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;Pooling=False");
            conn.Open();

            using var checkCmd = conn.CreateCommand();
            checkCmd.CommandText = "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name='__BackupMetadata';";
            if (Convert.ToInt32(checkCmd.ExecuteScalar()) == 0)
                return null;

            using var readCmd = conn.CreateCommand();
            readCmd.CommandText = "SELECT AppVersion, SchemaVersion, BackupDateUtc FROM __BackupMetadata LIMIT 1;";
            using var reader = readCmd.ExecuteReader();
            if (reader.Read())
            {
                string appVer = reader.GetString(0);
                string schemaVer = reader.GetString(1);
                DateTime.TryParse(reader.GetString(2), null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime dt);
                return new BackupMetadata(appVer, schemaVer, dt);
            }
        }
        catch
        {
            // النسخ القديمة لا تحتوي على __BackupMetadata
        }
        return null;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"TryDeleteFile failed for '{path}': {ex.Message}");
        }
    }
}
