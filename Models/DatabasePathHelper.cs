namespace ExpenseApp.Models;

/// <summary>
/// يوفر المسار الموحد لقاعدة بيانات SQLite عبر جميع المنصات مع دعم ترحيل المسارات القديمة.
/// </summary>
public static class DatabasePathHelper
{
    public const string DatabaseFileName = "ExpenseDB.db";

    private static string? _overrideDirectory;

    /// <summary>
    /// يتيح تحديد مجلد مخصص للاختبارات الآلية فقط.
    /// </summary>
    public static void SetTestDirectory(string? directory)
    {
        _overrideDirectory = directory;
    }

    public static string GetAppDataDirectory()
    {
        if (!string.IsNullOrWhiteSpace(_overrideDirectory))
            return _overrideDirectory;

#if ANDROID || IOS || MACCATALYST || WINDOWS
        try
        {
            return FileSystem.AppDataDirectory;
        }
        catch
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
#else
        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#endif
    }

    public static string GetDatabasePath()
    {
        string directory = GetAppDataDirectory();
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, DatabaseFileName);
    }

    /// <summary>
    /// يتحقق من وجود قاعدة بيانات قديمة في مسار ApplicationData (الإصدارات السابقة على Android)
    /// وينقلها بأمان إلى المسار الموحد إذا لم تكن قاعدة البيانات الجديدة موجودة بعد.
    /// </summary>
    public static void MigrateLegacyDatabasePathIfNeeded()
    {
        if (!string.IsNullOrWhiteSpace(_overrideDirectory))
            return;

        string targetPath = GetDatabasePath();
        if (File.Exists(targetPath))
            return;

        string legacyAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(legacyAppData))
            return;

        string[] legacyCandidates =
        [
            Path.Combine(legacyAppData, DatabaseFileName),
            $"{legacyAppData}\\{DatabaseFileName}"
        ];

        foreach (string candidate in legacyCandidates)
        {
            if (string.Equals(candidate, targetPath, StringComparison.OrdinalIgnoreCase))
                continue;

            if (File.Exists(candidate))
            {
                File.Copy(candidate, targetPath, overwrite: false);

                string walSource = candidate + "-wal";
                if (File.Exists(walSource))
                    File.Copy(walSource, targetPath + "-wal", overwrite: false);

                string shmSource = candidate + "-shm";
                if (File.Exists(shmSource))
                    File.Copy(shmSource, targetPath + "-shm", overwrite: false);

                break;
            }
        }
    }
}
