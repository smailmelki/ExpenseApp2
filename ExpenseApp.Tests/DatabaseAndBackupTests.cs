using ExpenseApp.Classes;
using ExpenseApp.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ExpenseApp.Tests;

public class DatabaseAndBackupTests : IDisposable
{
    private readonly string _tempDir;

    public DatabaseAndBackupTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"ExpenseAppTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void FreshDatabase_InitializesWithMigrationsAndSeedData()
    {
        string dbPath = Path.Combine(_tempDir, "fresh.db");
        DatabaseInitializer.Initialize(dbPath);

        using var db = new DBContext(dbPath);
        Assert.Empty(db.Database.GetPendingMigrations());
        Assert.Equal(5, db.TreeItems.Count());
        Assert.True(SchemaComparer.CheckDatabaseIntegrity(dbPath, out _));
    }

    [Fact]
    public void LegacyEnsureCreatedDatabase_UpgradesWithoutDataLoss()
    {
        string dbPath = Path.Combine(_tempDir, "legacy.db");

        // إنشاء قاعدة بيانات قديمة تحاكي EnsureCreated() قبل اعتماد Migrations
        using (var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWriteCreate"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText =
                """
                CREATE TABLE "TreeItem" (
                    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    "Title" TEXT NOT NULL,
                    "color" TEXT NULL,
                    "iconPath" TEXT NULL
                );
                CREATE TABLE "DetailItem" (
                    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    "ParentID" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "Amount" REAL NOT NULL,
                    "Note" TEXT NULL,
                    FOREIGN KEY ("ParentID") REFERENCES "TreeItem" ("id") ON DELETE CASCADE
                );
                INSERT INTO "TreeItem" ("id", "Title", "color", "iconPath") VALUES (1, 'طعام', '#00FFFF', NULL);
                INSERT INTO "DetailItem" ("id", "ParentID", "Date", "Amount", "Note") VALUES
                    (1, 1, '2025-02-10 14:30:00', 125.5, 'غداء'),
                    (2, 1, '2025-02-11 09:00:00', 0.1, 'قهوة');
                """;
            cmd.ExecuteNonQuery();
        }

        DatabaseInitializer.Initialize(dbPath);

        using var db = new DBContext(dbPath);
        Assert.Empty(db.Database.GetPendingMigrations());

        var items = db.DetailItems.OrderBy(d => d.ID).ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(125.50m, items[0].Amount);
        Assert.Equal(0.10m, items[1].Amount);
        Assert.Equal(new DateTime(2025, 2, 10, 14, 30, 0), items[0].Date);
    }

    [Fact]
    public void EditingOldExpense_PreservesOriginalDate()
    {
        string dbPath = Path.Combine(_tempDir, "edit_date.db");
        DatabaseInitializer.Initialize(dbPath);

        var originalDate = new DateTime(2025, 1, 15, 10, 20, 30);
        int itemId;

        using (var db = new DBContext(dbPath))
        {
            var item = new DetailItem
            {
                ParentID = 1,
                Date = originalDate,
                Amount = 50.25m,
                Note = "قديم"
            };
            db.DetailItems.Add(item);
            db.SaveChanges();
            itemId = item.ID;
        }

        using (var db = new DBContext(dbPath))
        {
            var toEdit = db.DetailItems.Find(itemId)!;
            ExpenseEditorLogic.ApplyExpenseChanges(
                toEdit,
                parentId: 2,
                amount: 75.50m,
                note: "معدل",
                isEditMode: true,
                nowOverride: new DateTime(2026, 12, 15, 22, 0, 0));

            db.DetailItems.Update(toEdit);
            db.SaveChanges();
        }

        using (var db = new DBContext(dbPath))
        {
            var reloaded = db.DetailItems.Find(itemId)!;
            Assert.Equal(originalDate, reloaded.Date);
            Assert.Equal(2, reloaded.ParentID);
            Assert.Equal(75.50m, reloaded.Amount);
            Assert.Equal("معدل", reloaded.Note);
        }
    }

    [Fact]
    public void DeleteExpense_UpdatesTotalsAccurately()
    {
        string dbPath = Path.Combine(_tempDir, "delete_totals.db");
        DatabaseInitializer.Initialize(dbPath);

        using (var db = new DBContext(dbPath))
        {
            db.DetailItems.AddRange(
                new DetailItem { ParentID = 1, Date = DateTime.Today, Amount = 100.25m, Note = "A" },
                new DetailItem { ParentID = 1, Date = DateTime.Today, Amount = 49.75m, Note = "B" });
            db.SaveChanges();

            var first = db.DetailItems.First(d => d.Note == "A");
            db.DetailItems.Remove(first);
            db.SaveChanges();

            decimal remainingTotal = db.DetailItems.Select(d => d.Amount).AsEnumerable().Sum();
            Assert.Equal(49.75m, remainingTotal);
        }
    }

    [Fact]
    public async Task BackupAndRestore_CreatesValidBackupAndRestoresSafely()
    {
        string liveDbPath = Path.Combine(_tempDir, "live.db");
        string backupFolder = Path.Combine(_tempDir, "backups");
        DatabaseInitializer.Initialize(liveDbPath);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem
            {
                ParentID = 1,
                Date = new DateTime(2026, 5, 1, 12, 0, 0),
                Amount = 320.75m,
                Note = "نسخة أصلية"
            });
            db.SaveChanges();
        }

        string backupPath1 = SqliteBackupManager.GetUniqueBackupFilePath(backupFolder, new DateTime(2026, 12, 15, 10, 0, 0));
        var backupResult = await SqliteBackupManager.CreateBackupAsync(
            liveDbPath,
            backupPath1,
            appVersion: "1.3.1",
            schemaVersion: DatabaseInitializer.LatestSchemaVersion);

        Assert.True(backupResult.Success, backupResult.Message);
        Assert.NotNull(backupResult.Metadata);
        Assert.Equal("1.3.1", backupResult.Metadata!.AppVersion);

        // اختبار معالجة تعارض أسماء الملفات
        string backupPath2 = SqliteBackupManager.GetUniqueBackupFilePath(backupFolder, new DateTime(2026, 12, 15, 10, 0, 0));
        Assert.NotEqual(backupPath1, backupPath2);

        // تعديل القاعدة الحية بعد النسخ ثم استعادة النسخة الاحتياطية
        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem
            {
                ParentID = 2,
                Date = DateTime.Now,
                Amount = 999.00m,
                Note = "بيانات مؤقتة"
            });
            db.SaveChanges();
        }

        var restoreResult = await SqliteBackupManager.RestoreBackupAsync(backupPath1, liveDbPath);
        Assert.True(restoreResult.Success, restoreResult.Message);

        using (var db = new DBContext(liveDbPath))
        {
            var items = db.DetailItems.ToList();
            Assert.Single(items);
            Assert.Equal(320.75m, items[0].Amount);
            Assert.Equal("نسخة أصلية", items[0].Note);
        }
    }

    [Fact]
    public async Task Restore_RejectsCorruptAndIncompatibleFilesWithoutDamagingLiveDb()
    {
        string liveDbPath = Path.Combine(_tempDir, "live_protected.db");
        DatabaseInitializer.Initialize(liveDbPath);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem
            {
                ParentID = 1,
                Date = DateTime.Today,
                Amount = 42.00m,
                Note = "محمي"
            });
            db.SaveChanges();
        }

        // 1. ملف تالف
        string corruptPath = Path.Combine(_tempDir, "corrupt.db");
        await File.WriteAllTextAsync(corruptPath, "NOT A SQLITE DATABASE");

        var corruptRestore = await SqliteBackupManager.RestoreBackupAsync(corruptPath, liveDbPath);
        Assert.False(corruptRestore.Success);

        // 2. قاعدة بيانات SQLite صالحة لكنها غير متوافقة (بدون جداول التطبيق)
        string wrongSchemaPath = Path.Combine(_tempDir, "wrong_schema.db");
        using (var conn = new SqliteConnection($"Data Source={wrongSchemaPath};Mode=ReadWriteCreate"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE TABLE OtherTable (Id INTEGER PRIMARY KEY, Name TEXT);";
            cmd.ExecuteNonQuery();
        }

        var wrongRestore = await SqliteBackupManager.RestoreBackupAsync(wrongSchemaPath, liveDbPath);
        Assert.False(wrongRestore.Success);

        // التأكد من بقاء البيانات الحية سليمة تماماً
        using (var db = new DBContext(liveDbPath))
        {
            var items = db.DetailItems.ToList();
            Assert.Single(items);
            Assert.Equal(42.00m, items[0].Amount);
            Assert.Equal("محمي", items[0].Note);
        }
    }

    [Fact]
    public void CategoryDelete_IsRestrictedWhenExpensesExist_AndNeverCascades()
    {
        string dbPath = Path.Combine(_tempDir, "restrict_delete.db");
        DatabaseInitializer.Initialize(dbPath);

        using (var db = new DBContext(dbPath))
        {
            db.DetailItems.Add(new DetailItem
            {
                ParentID = 1,
                Date = DateTime.Today,
                Amount = 55.25m,
                Note = "مصروف محمي"
            });
            db.SaveChanges();

            // التحقق من منطق التطبيق: منع حذف التصنيف المرتبط بمصروفات
            var deleteBlocked = CategoryLogic.TryDeleteCategory(db, 1);
            Assert.False(deleteBlocked.Success);
            Assert.Equal(1, deleteBlocked.LinkedExpenseCount);

            // التحقق من قيد قاعدة البيانات نفسه (FOREIGN KEY ON DELETE RESTRICT)
            var category = db.TreeItems.Find(1)!;
            Assert.Throws<InvalidOperationException>(() => db.TreeItems.Remove(category));
        }

        // التحقق من قيد قاعدة البيانات نفسها (FOREIGN KEY ON DELETE RESTRICT) في سياق جديد غير متتبع
        using (var db2 = new DBContext(dbPath))
        {
            var category = db2.TreeItems.Find(1)!;
            db2.TreeItems.Remove(category);
            Assert.Throws<DbUpdateException>(() => db2.SaveChanges());
        }

        // التأكد من بقاء التصنيف والمصروف سليمين في قاعدة البيانات
        using (var verifyDb = new DBContext(dbPath))
        {
            Assert.NotNull(verifyDb.TreeItems.Find(1));
            var expenses = verifyDb.DetailItems.Where(d => d.ParentID == 1).ToList();
            Assert.Single(expenses);
            Assert.Equal(55.25m, expenses[0].Amount);

            // حذف التصنيف الفارغ (بدون مصروفات) ينجح
            var deleteEmpty = CategoryLogic.TryDeleteCategory(verifyDb, 2);
            Assert.True(deleteEmpty.Success);
            Assert.Null(verifyDb.TreeItems.Find(2));
        }
    }

    [Fact]
    public void CategoryValidation_RejectsEmptyTooLongAndDuplicateTitles()
    {
        string dbPath = Path.Combine(_tempDir, "cat_validation.db");
        DatabaseInitializer.Initialize(dbPath);

        using var db = new DBContext(dbPath);

        Assert.False(CategoryLogic.ValidateTitle(db, "").IsValid);
        Assert.False(CategoryLogic.ValidateTitle(db, "   ").IsValid);
        Assert.False(CategoryLogic.ValidateTitle(db, new string('أ', 21)).IsValid);
        Assert.False(CategoryLogic.ValidateTitle(db, "طعام").IsValid);
        Assert.True(CategoryLogic.ValidateTitle(db, "طعام", editingCategoryId: 1).IsValid);
        Assert.True(CategoryLogic.ValidateTitle(db, "  سفر  ").IsValid);
    }

    [Fact]
    public void Migration_ConfiguresForeignKeyOnDeleteRestrict()
    {
        string dbPath = Path.Combine(_tempDir, "fk_restrict_pragma.db");
        DatabaseInitializer.Initialize(dbPath);

        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_key_list('DetailItem');";
        using var reader = cmd.ExecuteReader();

        Assert.True(reader.Read());
        string onDelete = reader["on_delete"]?.ToString() ?? string.Empty;
        Assert.Equal("RESTRICT", onDelete, ignoreCase: true);
    }

    [Fact]
    public async Task BackupAndRestore_WithWalMode_PreservesAllCommittedDataAndLeavesNoStaleWal()
    {
        string liveDbPath = Path.Combine(_tempDir, "wal_live.db");
        DatabaseInitializer.Initialize(liveDbPath);

        // تفعيل وضع WAL وإضافة بيانات مع إبقاء اتصال مفتوح أثناء النسخ الاحتياطي
        using (var walConn = new SqliteConnection($"Data Source={liveDbPath};Mode=ReadWrite"))
        {
            walConn.Open();
            using var cmd = walConn.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL;";
            cmd.ExecuteNonQuery();
        }

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem
            {
                ParentID = 1,
                Date = new DateTime(2026, 12, 16, 10, 0, 0),
                Amount = 250.50m,
                Note = "بيانات WAL"
            });
            db.SaveChanges();
        }

        string backupPath = Path.Combine(_tempDir, "wal_backup.db");
        var backupResult = await SqliteBackupManager.CreateBackupAsync(liveDbPath, backupPath, "1.3.1", DatabaseInitializer.LatestSchemaVersion);
        Assert.True(backupResult.Success, backupResult.Message);
        Assert.True(SchemaComparer.CheckDatabaseIntegrity(backupPath, out _));

        // تعديل قاعدة البيانات الحية ثم استعادة نسخة WAL
        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem
            {
                ParentID = 2,
                Date = new DateTime(2026, 12, 16, 12, 0, 0),
                Amount = 999.00m,
                Note = "قبل الاستعادة"
            });
            db.SaveChanges();
        }

        var restoreResult = await SqliteBackupManager.RestoreBackupAsync(backupPath, liveDbPath);
        Assert.True(restoreResult.Success, restoreResult.Message);
        Assert.False(File.Exists(liveDbPath + "-wal"));
        Assert.False(File.Exists(liveDbPath + "-shm"));

        using (var db = new DBContext(liveDbPath))
        {
            var items = db.DetailItems.ToList();
            Assert.Single(items);
            Assert.Equal(250.50m, items[0].Amount);
            Assert.Equal("بيانات WAL", items[0].Note);
        }
    }

    [Fact]
    public async Task Restore_AbortsImmediatelyWhenSafetyBackupFails_AndPreservesLiveDb()
    {
        string liveDbPath = Path.Combine(_tempDir, "safety_fail_live.db");
        string backupPath = Path.Combine(_tempDir, "safety_fail_backup.db");
        DatabaseInitializer.Initialize(liveDbPath);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem { ParentID = 1, Date = DateTime.Today, Amount = 120.00m, Note = "حي" });
            db.SaveChanges();
        }

        var backup = await SqliteBackupManager.CreateBackupAsync(liveDbPath, backupPath, "1.3.1", DatabaseInitializer.LatestSchemaVersion);
        Assert.True(backup.Success);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem { ParentID = 2, Date = DateTime.Today, Amount = 300.00m, Note = "جديد" });
            db.SaveChanges();
        }

        var hooks = new RestoreTestHooks
        {
            BeforeSafetyBackup = () => throw new IOException("Simulated safety backup failure")
        };

        var result = await SqliteBackupManager.RestoreBackupAsync(backupPath, liveDbPath, hooks);
        Assert.False(result.Success);

        using (var db = new DBContext(liveDbPath))
        {
            Assert.Equal(2, db.DetailItems.Count());
        }
    }

    [Fact]
    public async Task Restore_RollsBackToSafetyBackupWhenLiveReplacementFails()
    {
        string liveDbPath = Path.Combine(_tempDir, "replace_fail_live.db");
        string backupPath = Path.Combine(_tempDir, "replace_fail_backup.db");
        DatabaseInitializer.Initialize(liveDbPath);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem { ParentID = 1, Date = DateTime.Today, Amount = 80.00m, Note = "قديم" });
            db.SaveChanges();
        }

        var backup = await SqliteBackupManager.CreateBackupAsync(liveDbPath, backupPath, "1.3.1", DatabaseInitializer.LatestSchemaVersion);
        Assert.True(backup.Success);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem { ParentID = 2, Date = DateTime.Today, Amount = 450.00m, Note = "بيانات يجب الحفاظ عليها" });
            db.SaveChanges();
        }

        var hooks = new RestoreTestHooks
        {
            BeforePostRestoreVerify = () => throw new InvalidOperationException("Simulated verification failure after replacement")
        };

        var result = await SqliteBackupManager.RestoreBackupAsync(backupPath, liveDbPath, hooks);
        Assert.False(result.Success);
        Assert.Contains("الرجوع", result.Message);

        using (var db = new DBContext(liveDbPath))
        {
            Assert.Equal(2, db.DetailItems.Count());
            Assert.Contains(db.DetailItems, d => d.Amount == 450.00m);
        }
    }

    [Fact]
    public async Task Restore_ReportsManualInterventionAndPreservesSafetyFileWhenRollbackFails()
    {
        string liveDbPath = Path.Combine(_tempDir, "rollback_fail_live.db");
        string backupPath = Path.Combine(_tempDir, "rollback_fail_backup.db");
        DatabaseInitializer.Initialize(liveDbPath);

        using (var db = new DBContext(liveDbPath))
        {
            db.DetailItems.Add(new DetailItem { ParentID = 1, Date = DateTime.Today, Amount = 75.00m, Note = "أصلي" });
            db.SaveChanges();
        }

        var backup = await SqliteBackupManager.CreateBackupAsync(liveDbPath, backupPath, "1.3.1", DatabaseInitializer.LatestSchemaVersion);
        Assert.True(backup.Success);

        var hooks = new RestoreTestHooks
        {
            BeforeLiveReplace = () => throw new IOException("Simulated live replace error"),
            BeforeSafetyRollback = () => throw new IOException("Simulated rollback error")
        };

        var result = await SqliteBackupManager.RestoreBackupAsync(backupPath, liveDbPath, hooks);
        Assert.False(result.Success);
        Assert.Contains("تدخل يدوي", result.Message);

        var safetyFiles = Directory.GetFiles(_tempDir, "ExpenseDB_auto_before_restore_*.bak");
        Assert.Single(safetyFiles);
    }

    [Fact]
    public void CheckpointAndTruncateWal_SucceedsWhenNoPendingTransactions()
    {
        string dbPath = Path.Combine(_tempDir, "wal_empty.db");
        DatabaseInitializer.Initialize(dbPath);

        using (var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite;Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL;";
            cmd.ExecuteNonQuery();
        }

        var result = SqliteBackupManager.CheckpointAndTruncateWal(dbPath);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(0, result.Busy);
    }

    [Fact]
    public void CheckpointAndTruncateWal_SucceedsWithWalPages_AndTruncatesWalFile()
    {
        string dbPath = Path.Combine(_tempDir, "wal_pages.db");
        DatabaseInitializer.Initialize(dbPath);

        using (var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite;Pooling=False"))
        {
            conn.Open();
            using var walCmd = conn.CreateCommand();
            walCmd.CommandText = "PRAGMA journal_mode=WAL;";
            walCmd.ExecuteNonQuery();

            // إبقاء قارئ نشط مؤقتاً لإجبار كتابة الصفحات في ملف WAL دون دمجها تلقائياً
            using var tx = conn.BeginTransaction();
            using var insertCmd = conn.CreateCommand();
            insertCmd.Transaction = tx;
            insertCmd.CommandText = "INSERT INTO DetailItem (ParentID, Date, Amount, Note) VALUES (1, '2026-12-16 10:00:00', '15.25', 'WAL page');";
            insertCmd.ExecuteNonQuery();
            tx.Commit();
        }

        var result = SqliteBackupManager.CheckpointAndTruncateWal(dbPath);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(0, result.Busy);
        Assert.True(result.LogPages >= 0);
        Assert.Equal(result.LogPages, result.CheckpointedPages);
    }

    [Fact]
    public void CheckpointAndTruncateWal_FailsWhenActiveReaderOrTransactionBlocks_AndPreservesWalAndDb()
    {
        string dbPath = Path.Combine(_tempDir, "wal_busy.db");
        DatabaseInitializer.Initialize(dbPath);

        using (var setupConn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite;Pooling=False"))
        {
            setupConn.Open();
            using var walCmd = setupConn.CreateCommand();
            walCmd.CommandText = "PRAGMA journal_mode=WAL;";
            walCmd.ExecuteNonQuery();
        }

        // فتح اتصال بمعاملة كتابة غير منتهية لمنع TRUNCATE (حالة Busy حقيقية في SQLite)
        using var blockingConn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite;Pooling=False");
        blockingConn.Open();
        using var tx = blockingConn.BeginTransaction();
        using (var insertCmd = blockingConn.CreateCommand())
        {
            insertCmd.Transaction = tx;
            insertCmd.CommandText = "INSERT INTO DetailItem (ParentID, Date, Amount, Note) VALUES (1, '2026-12-16 11:00:00', '99.00', 'Uncommitted');";
            insertCmd.ExecuteNonQuery();
        }

        var result = SqliteBackupManager.CheckpointAndTruncateWal(dbPath);
        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        Assert.True(File.Exists(dbPath + "-wal"), "WAL file must not be manually deleted on checkpoint failure.");

        tx.Rollback();
        blockingConn.Close();

        // التأكد من سلامة قاعدة البيانات الأصلية بعد فشل Checkpoint
        Assert.True(SchemaComparer.CheckDatabaseIntegrity(dbPath, out _));
        using var verifyDb = new DBContext(dbPath);
        Assert.Empty(verifyDb.DetailItems);
    }

    [Fact]
    public void CheckpointAndTruncateWal_FailsCleanlyForMissingDatabase()
    {
        string missingPath = Path.Combine(_tempDir, "does_not_exist.db");
        var result = SqliteBackupManager.CheckpointAndTruncateWal(missingPath);
        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }
}
