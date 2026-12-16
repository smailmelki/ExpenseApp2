using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ExpenseApp.Models;

/// <summary>
/// يدير تهيئة قاعدة البيانات وتنفيذ EF Core Migrations بأمان مع دعم ترقية قواعد البيانات القديمة.
/// </summary>
public static class DatabaseInitializer
{
    public const string InitialMigrationId = "20261215000001_InitialCreate";
    public const string LatestSchemaVersion = "20261216000003_RestrictCategoryDelete";
    private const string ProductVersion = "10.0.16";

    public static void Initialize(string? customDatabasePath = null)
    {
        if (string.IsNullOrWhiteSpace(customDatabasePath))
        {
            DatabasePathHelper.MigrateLegacyDatabasePathIfNeeded();
        }

        string dbPath = string.IsNullOrWhiteSpace(customDatabasePath)
            ? DatabasePathHelper.GetDatabasePath()
            : customDatabasePath;

        string? preMigrationBackup = null;

        try
        {
            bool dbExisted = File.Exists(dbPath) && new FileInfo(dbPath).Length > 0;

            using var db = string.IsNullOrWhiteSpace(customDatabasePath)
                ? new DBContext()
                : new DBContext(customDatabasePath);

            if (dbExisted)
            {
                BaselineLegacyEnsureCreatedIfNeeded(dbPath);

                var pending = db.Database.GetPendingMigrations().ToList();
                if (pending.Count > 0)
                {
                    preMigrationBackup = dbPath + ".pre_migration.bak";
                    CreateAtomicFileBackup(dbPath, preMigrationBackup);
                }
            }

            db.Database.Migrate();

            if (!string.IsNullOrEmpty(preMigrationBackup) && File.Exists(preMigrationBackup))
            {
                SqliteConnection.ClearAllPools();
                File.Delete(preMigrationBackup);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Database migration failed: {ex}");

            // استعادة النسخة الاحتياطية التلقائية عند فشل الترحيل لمنع تلف قاعدة البيانات
            if (!string.IsNullOrEmpty(preMigrationBackup) && File.Exists(preMigrationBackup))
            {
                try
                {
                    SqliteConnection.ClearAllPools();
                    if (File.Exists(dbPath + "-wal")) File.Delete(dbPath + "-wal");
                    if (File.Exists(dbPath + "-shm")) File.Delete(dbPath + "-shm");
                    File.Copy(preMigrationBackup, dbPath, overwrite: true);
                }
                catch (Exception restoreEx)
                {
                    Debug.WriteLine($"Failed to restore pre-migration backup: {restoreEx}");
                }
            }

            throw;
        }
    }

    public static string GetCurrentSchemaVersion(DBContext db)
    {
        try
        {
            var applied = db.Database.GetAppliedMigrations().ToList();
            return applied.LastOrDefault() ?? "0";
        }
        catch
        {
            return "unknown";
        }
    }

    private static void BaselineLegacyEnsureCreatedIfNeeded(string dbPath)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadWrite");
        conn.Open();

        bool hasTreeItem = TableExists(conn, "TreeItem");
        bool hasDetailItem = TableExists(conn, "DetailItem");
        bool hasMigrationsHistory = TableExists(conn, "__EFMigrationsHistory");

        if (hasTreeItem && hasDetailItem && !hasMigrationsHistory)
        {
            using var tx = conn.BeginTransaction();
            using (var createCmd = conn.CreateCommand())
            {
                createCmd.Transaction = tx;
                createCmd.CommandText =
                    """
                    CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                        "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                        "ProductVersion" TEXT NOT NULL
                    );
                    """;
                createCmd.ExecuteNonQuery();
            }

            using (var insertCmd = conn.CreateCommand())
            {
                insertCmd.Transaction = tx;
                insertCmd.CommandText =
                    """
                    INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                    VALUES ($id, $ver);
                    """;
                insertCmd.Parameters.AddWithValue("$id", InitialMigrationId);
                insertCmd.Parameters.AddWithValue("$ver", ProductVersion);
                insertCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
    }

    private static bool TableExists(SqliteConnection conn, string tableName)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=$name;";
        cmd.Parameters.AddWithValue("$name", tableName);
        var count = Convert.ToInt32(cmd.ExecuteScalar());
        return count > 0;
    }

    private static void CreateAtomicFileBackup(string sourcePath, string backupPath)
    {
        SqliteConnection.ClearAllPools();
        using var sourceConn = new SqliteConnection($"Data Source={sourcePath};Mode=ReadOnly;Pooling=False");
        using var destConn = new SqliteConnection($"Data Source={backupPath};Mode=ReadWriteCreate;Pooling=False");
        sourceConn.Open();
        destConn.Open();
        sourceConn.BackupDatabase(destConn);
    }
}
