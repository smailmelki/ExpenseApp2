using Microsoft.Data.Sqlite;

namespace ExpenseApp.Classes;

public static class SchemaComparer
{
    private static readonly HashSet<string> RequiredAppTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "TreeItem",
        "DetailItem"
    };

    private static readonly Dictionary<string, string[]> RequiredColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TreeItem"] = ["id", "Title", "color", "iconPath"],
        ["DetailItem"] = ["id", "ParentID", "Date", "Amount", "Note"]
    };

    /// <summary>
    /// يتحقق من سلامة ملف SQLite باستخدام PRAGMA integrity_check.
    /// </summary>
    public static bool CheckDatabaseIntegrity(string dbPath, out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath) || new FileInfo(dbPath).Length == 0)
        {
            errorMessage = "ملف قاعدة البيانات غير موجود أو فارغ.";
            return false;
        }

        try
        {
            using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
            conn.Open();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check;";
            var result = cmd.ExecuteScalar()?.ToString();
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = $"فشل فحص سلامة قاعدة البيانات: {result}";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// يتحقق من أن ملف النسخة الاحتياطية يحتوي على جداول وأعمدة التطبيق الأساسية المتوافقة.
    /// </summary>
    public static bool ValidateBackupSchema(string backupDbPath, out string? errorMessage)
    {
        errorMessage = null;
        if (!CheckDatabaseIntegrity(backupDbPath, out errorMessage))
            return false;

        try
        {
            using var conn = new SqliteConnection($"Data Source={backupDbPath};Mode=ReadOnly");
            conn.Open();

            var tables = GetTableNames(conn);
            foreach (var requiredTable in RequiredAppTables)
            {
                if (!tables.Contains(requiredTable, StringComparer.OrdinalIgnoreCase))
                {
                    errorMessage = $"الجدول المطلوب '{requiredTable}' غير موجود في النسخة الاحتياطية.";
                    return false;
                }

                var columns = GetColumnInfo(conn, requiredTable);
                var columnNames = columns.Select(c => c.Name).Where(n => n != null).ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var requiredCol in RequiredColumns[requiredTable])
                {
                    if (!columnNames.Contains(requiredCol))
                    {
                        errorMessage = $"العمود المطلوب '{requiredCol}' غير موجود في الجدول '{requiredTable}'.";
                        return false;
                    }
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static bool CompareSchemas(string originalDbPath, string backupDbPath)
    {
        try
        {
            if (!CheckDatabaseIntegrity(originalDbPath, out _) || !CheckDatabaseIntegrity(backupDbPath, out _))
                return false;

            using var originalConn = new SqliteConnection($"Data Source={originalDbPath};Mode=ReadOnly");
            using var backupConn = new SqliteConnection($"Data Source={backupDbPath};Mode=ReadOnly");
            originalConn.Open();
            backupConn.Open();

            var originalTables = GetAppTableNames(originalConn);
            var backupTables = GetAppTableNames(backupConn);

            if (!originalTables.SequenceEqual(backupTables, StringComparer.OrdinalIgnoreCase))
                return false;

            foreach (var tableName in originalTables)
            {
                var origCols = GetColumnInfo(originalConn, tableName);
                var backCols = GetColumnInfo(backupConn, tableName);
                if (!origCols.SequenceEqual(backCols))
                    return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static List<string> GetTableNames(SqliteConnection connection)
    {
        var tableNames = new List<string>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type='table';";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            tableNames.Add(reader.GetString(0));
        }
        return tableNames.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> GetAppTableNames(SqliteConnection connection)
    {
        return GetTableNames(connection)
            .Where(t => !t.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(t, "__EFMigrationsHistory", StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(t, "__BackupMetadata", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public static List<ColumnInfo> GetColumnInfo(SqliteConnection connection, string tableName)
    {
        // التحقق من اسم الجدول لمنع حقن SQL
        if (!RequiredAppTables.Contains(tableName))
            throw new ArgumentException($"Invalid table name: {tableName}", nameof(tableName));

        var columns = new List<ColumnInfo>();
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info(\"{tableName}\");";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            // PRAGMA table_info: 0=cid, 1=name, 2=type, 3=notnull, 4=dflt_value, 5=pk
            var info = new ColumnInfo
            {
                Name = reader.IsDBNull(1) ? null : reader.GetString(1),
                Type = reader.IsDBNull(2) ? null : reader.GetString(2),
                NotNull = !reader.IsDBNull(3) && reader.GetInt32(3) == 1,
                DefaultValue = reader.IsDBNull(4) ? null : reader.GetValue(4)?.ToString(),
                PrimaryKey = !reader.IsDBNull(5) && reader.GetInt32(5) > 0
            };
            columns.Add(info);
        }
        return columns.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public class ColumnInfo : IEquatable<ColumnInfo>
    {
        public string? Name { get; set; }
        public string? Type { get; set; }
        public bool NotNull { get; set; }
        public string? DefaultValue { get; set; }
        public bool PrimaryKey { get; set; }

        public bool Equals(ColumnInfo? other)
        {
            if (other is null) return false;

            return string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(Type, other.Type, StringComparison.OrdinalIgnoreCase) &&
                   NotNull == other.NotNull &&
                   Equals(DefaultValue, other.DefaultValue) &&
                   PrimaryKey == other.PrimaryKey;
        }

        public override bool Equals(object? obj) => Equals(obj as ColumnInfo);

        public override int GetHashCode() =>
            HashCode.Combine(
                Name?.ToUpperInvariant(),
                Type?.ToUpperInvariant(),
                NotNull,
                DefaultValue,
                PrimaryKey);
    }
}
