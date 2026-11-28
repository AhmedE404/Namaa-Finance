using Microsoft.Data.Sqlite;

namespace NamaaFinance.Data;

/// <summary>
/// Initializes the local SQLite database and applies forward-only schema migrations.
/// </summary>
public sealed class SqliteDatabaseInitializer
{
    private readonly SqliteConnectionFactory _factory;

    public SqliteDatabaseInitializer(SqliteConnectionFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);

        await using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA journal_mode = WAL;";
            await pragma.ExecuteNonQueryAsync(ct);
        }

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS SchemaMigrations (
                    Version INTEGER PRIMARY KEY,
                    AppliedAtUtc TEXT NOT NULL
                );
                """;
            await cmd.ExecuteNonQueryAsync(ct);
        }

        var currentVersion = await GetCurrentVersionAsync(conn, ct);
        if (currentVersion < 1)
        {
            await ApplyMigrationV1Async(conn, ct);
        }
    }

    private static async Task<int> GetCurrentVersionAsync(SqliteConnection conn, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(MAX(Version), 0) FROM SchemaMigrations;";
        var result = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result);
    }

    private static async Task ApplyMigrationV1Async(SqliteConnection conn, CancellationToken ct)
    {
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL COLLATE NOCASE UNIQUE,
                DisplayName TEXT NOT NULL,
                PasswordHash BLOB NOT NULL,
                PasswordSalt BLOB NOT NULL,
                IsAdmin INTEGER NOT NULL,
                Permissions INTEGER NOT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Patients (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL COLLATE NOCASE UNIQUE,
                FileNumber TEXT NOT NULL COLLATE NOCASE UNIQUE,
                Mobile1 TEXT NOT NULL,
                Mobile2 TEXT NULL,
                Landline TEXT NULL,
                TariffRegulation TEXT NOT NULL,
                Address TEXT NOT NULL,
                BirthDate TEXT NOT NULL,
                Shift INTEGER NOT NULL,
                SessionTypes INTEGER NOT NULL,
                Notes TEXT NULL,
                IsArchived INTEGER NOT NULL DEFAULT 0,
                CreatedByUser TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedByUser TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Patients_Shift ON Patients(Shift);
            CREATE INDEX IF NOT EXISTS IX_Patients_IsArchived ON Patients(IsArchived);

            CREATE TABLE IF NOT EXISTS Subscriptions (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientId INTEGER NOT NULL REFERENCES Patients(Id) ON DELETE RESTRICT,
                StartDate TEXT NOT NULL,
                EndDate TEXT NOT NULL,
                PaidAmount TEXT NOT NULL,
                RemainingAmount TEXT NOT NULL,
                ExcuseDays INTEGER NOT NULL DEFAULT 0,
                ExtendedEndDate TEXT NOT NULL,
                Type INTEGER NOT NULL,
                ReceptionistName TEXT NOT NULL,
                Notes TEXT NULL,
                CreatedByUser TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedByUser TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Subscriptions_PatientId ON Subscriptions(PatientId);
            CREATE INDEX IF NOT EXISTS IX_Subscriptions_StartDate ON Subscriptions(StartDate);
            CREATE INDEX IF NOT EXISTS IX_Subscriptions_ExtendedEndDate ON Subscriptions(ExtendedEndDate);

            CREATE TABLE IF NOT EXISTS AppSettings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );

            INSERT INTO SchemaMigrations (Version, AppliedAtUtc)
            VALUES (1, @appliedAtUtc);
            """;
        cmd.Parameters.AddWithValue("@appliedAtUtc", DateTime.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
    }
}
