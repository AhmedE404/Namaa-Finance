using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Security;
using NamaaFinance.Core.Services;
using NamaaFinance.Data;

namespace NamaaFinance.Tests;

internal sealed class ClinicTestContext : IAsyncDisposable
{
    public string DbPath { get; }
    public SqliteConnectionFactory ConnectionFactory { get; }
    public SqliteDatabaseInitializer Initializer { get; }
    public IUserRepository Users { get; }
    public IPatientRepository Patients { get; }
    public ISubscriptionRepository Subscriptions { get; }
    public ISettingsRepository Settings { get; }
    public IBackupService Backup { get; }
    public AuthService AuthService { get; }
    public PatientService PatientService { get; }
    public SubscriptionService SubscriptionService { get; }

    private ClinicTestContext(string dbPath)
    {
        DbPath = dbPath;
        ConnectionFactory = new SqliteConnectionFactory(dbPath);
        Initializer = new SqliteDatabaseInitializer(ConnectionFactory);
        Users = new SqliteUserRepository(ConnectionFactory);
        Patients = new SqlitePatientRepository(ConnectionFactory);
        Subscriptions = new SqliteSubscriptionRepository(ConnectionFactory);
        Settings = new SqliteSettingsRepository(ConnectionFactory);
        Backup = new SqliteBackupService(ConnectionFactory);
        AuthService = new AuthService(Users, new Pbkdf2PasswordHasher());
        PatientService = new PatientService(Patients, Subscriptions);
        SubscriptionService = new SubscriptionService(Subscriptions, Patients);
    }

    public static async Task<ClinicTestContext> CreateAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"namaa_test_{Guid.NewGuid():N}.db");
        var ctx = new ClinicTestContext(path);
        await ctx.Initializer.InitializeAsync();
        return ctx;
    }

    public ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = DbPath + suffix;
            if (File.Exists(p))
            {
                try { File.Delete(p); } catch { /* ignore temp cleanup lock */ }
            }
        }
        return ValueTask.CompletedTask;
    }
}
