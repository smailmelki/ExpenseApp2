#if ANDROID || IOS || MACCATALYST || WINDOWS
using CommunityToolkit.Maui.Storage;
#endif
using ExpenseApp.Classes;
using ExpenseApp.Models;
using Microsoft.Data.Sqlite;

public record BackupMetadata(string AppVersion, string SchemaVersion, DateTime BackupDateUtc);

public record BackupOperationResult(bool Success, string? FilePath, string Message, BackupMetadata? Metadata = null);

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
    /// ينشئ نسخة احتياطية متسقة عبر SQLite Backup API مع تضمين بيانات الإصدار والتحقق من السلامة.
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

            try
            {
                SqliteConnection.ClearAllPools();

                using (var sourceConn = new SqliteConnection($"Data Source={sourceDbPath};Mode=ReadOnly"))
                using (var tempConn = new SqliteConnection($"Data Source={tempFile};Mode=ReadWriteCreate"))
                {
                    sourceConn.Open();
                    tempConn.Open();
                    sourceConn.BackupDatabase(tempConn);
                }

                var metadata = new BackupMetadata(appVersion, schemaVersion, DateTime.UtcNow);
                WriteBackupMetadata(tempFile, metadata);

                if (!SchemaComparer.ValidateBackupSchema(tempFile, out string? integrityError))
                {
                    return new BackupOperationResult(false, null, integrityError ?? "فشل التحقق من سلامة النسخة الاحتياطية.");
                }

                SqliteConnection.ClearAllPools();
                File.Copy(tempFile, destinationFilePath, overwrite: true);

                return new BackupOperationResult(true, destinationFilePath, "تم إنشاء النسخة الاحتياطية والتحقق من سلامتها بنجاح.", metadata);
            }
            catch (Exception ex)
            {
                return new BackupOperationResult(false, null, $"فشل إنشاء النسخة الاحتياطية: {ex.Message}");
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                TryDeleteFile(tempFile);
            }
        });
    }

    /// <summary>
    /// يستعيد نسخة احتياطية بأمان عبر ملف مؤقت، مع التحقق من السلامة والبنية وأخذ نسخة احتياطية تلقائية قبل الاستبدال.
    /// </summary>
    public static Task<BackupOperationResult> RestoreBackupAsync(string backupFilePath, string targetDbPath)
    {
        return Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
                return new BackupOperationResult(false, null, "ملف النسخة الاحتياطية غير موجود.");

            if (string.IsNullOrWhiteSpace(targetDbPath))
                return new BackupOperationResult(false, null, "مسار قاعدة البيانات المستهدفة غير صالح.");

            string tempRestorePath = Path.Combine(
                Path.GetTempPath(),
                $"expense_restore_{Guid.NewGuid():N}.db");

            string? autoSafetyBackupPath = null;

            try
            {
                // 1. استعادة النسخة إلى ملف مؤقت أولاً
                File.Copy(backupFilePath, tempRestorePath, overwrite: true);

                // 2. التحقق من السلامة والبنية الأساسية للنسخة
                if (!SchemaComparer.ValidateBackupSchema(tempRestorePath, out string? schemaError))
                {
                    return new BackupOperationResult(false, null, schemaError ?? "ملف النسخة الاحتياطية غير صالح أو غير متوافق.");
                }

                // 3. ترقية النسخة المؤقتة إذا كانت من إصدار أقدم متوافق
                DatabaseInitializer.Initialize(tempRestorePath);

                // 4. التحقق من سلامة الملف المؤقت بعد الترقية
                if (!SchemaComparer.CheckDatabaseIntegrity(tempRestorePath, out string? postUpgradeError))
                {
                    return new BackupOperationResult(false, null, postUpgradeError ?? "فشل التحقق من سلامة النسخة بعد الترقية.");
                }

                var metadata = ReadBackupMetadata(tempRestorePath);

                // 5. إنشاء نسخة احتياطية تلقائية من قاعدة البيانات الحالية قبل الاستبدال
                SqliteConnection.ClearAllPools();
                if (File.Exists(targetDbPath) && new FileInfo(targetDbPath).Length > 0)
                {
                    string targetDir = Path.GetDirectoryName(targetDbPath) ?? Path.GetTempPath();
                    autoSafetyBackupPath = Path.Combine(targetDir, $"ExpenseDB_auto_before_restore_{DateTime.Now:yyyyMMdd_HHmmss}.bak");
                    try
                    {
                        using var currentConn = new SqliteConnection($"Data Source={targetDbPath};Mode=ReadOnly");
                        using var safetyConn = new SqliteConnection($"Data Source={autoSafetyBackupPath};Mode=ReadWriteCreate");
                        currentConn.Open();
                        safetyConn.Open();
                        currentConn.BackupDatabase(safetyConn);
                    }
                    catch
                    {
                        File.Copy(targetDbPath, autoSafetyBackupPath, overwrite: true);
                    }
                }

                // 6. استبدال قاعدة البيانات الحالية بطريقة آمنة
                SqliteConnection.ClearAllPools();
                TryDeleteFile(targetDbPath + "-wal");
                TryDeleteFile(targetDbPath + "-shm");

                using (var restoredConn = new SqliteConnection($"Data Source={tempRestorePath};Mode=ReadOnly"))
                using (var liveConn = new SqliteConnection($"Data Source={targetDbPath};Mode=ReadWriteCreate"))
                {
                    restoredConn.Open();
                    liveConn.Open();
                    restoredConn.BackupDatabase(liveConn);
                }

                SqliteConnection.ClearAllPools();

                // 7. التحقق النهائي من سلامة قاعدة البيانات الحية
                if (!SchemaComparer.CheckDatabaseIntegrity(targetDbPath, out string? liveError))
                {
                    RestoreSafetyBackup(autoSafetyBackupPath, targetDbPath);
                    return new BackupOperationResult(false, null, liveError ?? "فشل التحقق النهائي بعد الاستعادة؛ تم الرجوع للنسخة السابقة.");
                }

                return new BackupOperationResult(true, targetDbPath, "تمت استعادة النسخة الاحتياطية بنجاح.", metadata);
            }
            catch (Exception ex)
            {
                RestoreSafetyBackup(autoSafetyBackupPath, targetDbPath);
                return new BackupOperationResult(false, null, $"فشلت عملية الاستعادة: {ex.Message}");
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

    private static void WriteBackupMetadata(string dbPath, BackupMetadata metadata)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite");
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
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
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

    private static void RestoreSafetyBackup(string? safetyBackupPath, string targetDbPath)
    {
        if (string.IsNullOrEmpty(safetyBackupPath) || !File.Exists(safetyBackupPath))
            return;

        try
        {
            SqliteConnection.ClearAllPools();
            TryDeleteFile(targetDbPath + "-wal");
            TryDeleteFile(targetDbPath + "-shm");
            File.Copy(safetyBackupPath, targetDbPath, overwrite: true);
        }
        catch
        {
            // تجاهل أخطاء الاسترجاع الثانوي
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // تجاهل أخطاء حذف الملفات المؤقتة
        }
    }
}
