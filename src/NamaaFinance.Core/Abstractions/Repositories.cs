using NamaaFinance.Core.Models;

namespace NamaaFinance.Core.Abstractions;

public interface IUserRepository
{
    Task<int> CountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<UserAccount>> GetAllAsync(CancellationToken ct = default);
    Task<UserAccount?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<long> CreateAsync(UserAccount user, CancellationToken ct = default);
    Task UpdateAsync(UserAccount user, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
}

public interface IPatientRepository
{
    Task<IReadOnlyList<Patient>> SearchAsync(string? searchText, ClinicShift? shift, bool includeArchived, CancellationToken ct = default);
    Task<Patient?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<Patient?> GetByNameAsync(string fullName, CancellationToken ct = default);
    Task<Patient?> GetByFileNumberAsync(string fileNumber, CancellationToken ct = default);
    Task<long> CreateAsync(Patient patient, CancellationToken ct = default);
    Task UpdateAsync(Patient patient, CancellationToken ct = default);
    Task SetArchivedAsync(long id, bool isArchived, string updatedByUser, DateTime updatedAtUtc, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
}

public interface ISubscriptionRepository
{
    Task<IReadOnlyList<Subscription>> GetByPatientIdAsync(long patientId, CancellationToken ct = default);
    Task<IReadOnlyList<Subscription>> QueryAsync(ReportFilter filter, DateTime localToday, int expiringWarningDays, CancellationToken ct = default);
    Task<Subscription?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<int> CountByPatientIdAsync(long patientId, CancellationToken ct = default);
    Task<long> CreateAsync(Subscription subscription, CancellationToken ct = default);
    Task UpdateAsync(Subscription subscription, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task<ClinicSettings> GetAsync(CancellationToken ct = default);
    Task SaveAsync(ClinicSettings settings, CancellationToken ct = default);
}

public interface IBackupService
{
    string DatabasePath { get; }
    Task CreateBackupAsync(string destinationFilePath, CancellationToken ct = default);
    Task RestoreBackupAsync(string sourceFilePath, CancellationToken ct = default);
}
