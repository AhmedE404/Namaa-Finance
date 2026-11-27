using Microsoft.Data.Sqlite;
using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.Data;

/// <summary>
/// Performs online SQLite database backups and schema-validated restores.
/// </summary>
public sealed class SqliteBackupService : IBackupService
{
    private static readonly string[] RequiredTables = { "Users", "Patients", "Subscriptions", "SchemaMigrations" };

    private readonly SqliteConnectionFactory _factory;

    public SqliteBackupService(SqliteConnectionFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public string DatabasePath => _factory.DatabasePath;

    public async Task CreateBackupAsync(string destinationFilePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(destinationFilePath))
        {
            throw new DomainException("يرجى تحديد مسار صالح لحفظ النسخة الاحتياطية.");
        }

        var fullDest = Path.GetFullPath(destinationFilePath);
        if (string.Equals(fullDest, DatabasePath, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("لا يمكن حفظ النسخة الاحتياطية فوق ملف قاعدة البيانات النشط.");
        }

        await using var source = await _factory.CreateOpenConnectionAsync(ct);
        await BackupConnectionToFileAsync(source, fullDest, ct);
    }

    public async Task RestoreBackupAsync(string sourceFilePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            throw new DomainException("ملف النسخة الاحتياطية غير موجود.");
        }

        var fullSource = Path.GetFullPath(sourceFilePath);
        if (string.Equals(fullSource, DatabasePath, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("الملف المختار هو نفسه ملف قاعدة البيانات الحالي.");
        }

        await ValidateBackupDatabaseAsync(fullSource, ct);

        if (File.Exists(DatabasePath))
        {
            await using var currentConn = await _factory.CreateOpenConnectionAsync(ct);
            var preRestoreBackup = $"{DatabasePath}.before-restore-{DateTime.UtcNow:yyyyMMddHHmmss}.bak";
            await BackupConnectionToFileAsync(currentConn, preRestoreBackup, ct);

            await using var checkpoint = currentConn.CreateCommand();
            checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            await checkpoint.ExecuteNonQueryAsync(ct);
        }

        SqliteConnection.ClearAllPools();

        var srcBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = fullSource,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };

        await using var srcConn = new SqliteConnection(srcBuilder.ConnectionString);
        await srcConn.OpenAsync(ct);
        await using var destConn = await _factory.CreateOpenConnectionAsync(ct);
        srcConn.BackupDatabase(destConn);
    }

    private static async Task BackupConnectionToFileAsync(SqliteConnection source, string destinationFilePath, CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (File.Exists(destinationFilePath))
        {
            File.Delete(destinationFilePath);
        }

        var destBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = destinationFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        };

        await using var destination = new SqliteConnection(destBuilder.ConnectionString);
        await destination.OpenAsync(ct);
        source.BackupDatabase(destination);
    }

    private static async Task ValidateBackupDatabaseAsync(string filePath, CancellationToken ct)
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = filePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };

            await using var conn = new SqliteConnection(builder.ConnectionString);
            await conn.OpenAsync(ct);

            await using var check = conn.CreateCommand();
            check.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";

            var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using var reader = await check.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                tables.Add(reader.GetString(0));
            }

            foreach (var required in RequiredTables)
            {
                if (!tables.Contains(required))
                {
                    throw new DomainException("الملف المختار ليس نسخة احتياطية صالحة لبرنامج عيادة نماء.");
                }
            }
        }
        catch (SqliteException)
        {
            throw new DomainException("تعذر قراءة ملف النسخة الاحتياطية؛ تأكد أنه ملف قاعدة بيانات SQLite غير تالف.");
        }
    }
}
