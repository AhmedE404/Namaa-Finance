using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Security;
using NamaaFinance.Core.Services;
using NamaaFinance.Data;

namespace NamaaFinance.App;

/// <summary>
/// Composition root providing shared application services and repositories.
/// </summary>
public sealed class AppServices
{
    public SqliteConnectionFactory ConnectionFactory { get; }
    public SqliteDatabaseInitializer DatabaseInitializer { get; }
    public IUserRepository UserRepository { get; }
    public IPatientRepository PatientRepository { get; }
    public ISubscriptionRepository SubscriptionRepository { get; }
    public ISettingsRepository SettingsRepository { get; }
    public IBackupService BackupService { get; }
    public IPasswordHasher PasswordHasher { get; }
    public AuthService AuthService { get; }
    public PatientService PatientService { get; }
    public SubscriptionService SubscriptionService { get; }
    public IDialogService DialogService { get; }

    public UserAccount? CurrentUser { get; set; }
    public ClinicSettings CurrentSettings { get; set; } = new();

    public AppServices(string? databasePath = null)
    {
        var dbPath = string.IsNullOrWhiteSpace(databasePath)
            ? SqliteConnectionFactory.GetDefaultDatabasePath()
            : databasePath;

        ConnectionFactory = new SqliteConnectionFactory(dbPath);
        DatabaseInitializer = new SqliteDatabaseInitializer(ConnectionFactory);
        UserRepository = new SqliteUserRepository(ConnectionFactory);
        PatientRepository = new SqlitePatientRepository(ConnectionFactory);
        SubscriptionRepository = new SqliteSubscriptionRepository(ConnectionFactory);
        SettingsRepository = new SqliteSettingsRepository(ConnectionFactory);
        BackupService = new SqliteBackupService(ConnectionFactory);
        PasswordHasher = new Pbkdf2PasswordHasher();

        AuthService = new AuthService(UserRepository, PasswordHasher);
        PatientService = new PatientService(PatientRepository, SubscriptionRepository);
        SubscriptionService = new SubscriptionService(SubscriptionRepository, PatientRepository);
        DialogService = new WpfDialogService();
    }
}
