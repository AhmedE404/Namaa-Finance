using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.Core.Services;

/// <summary>
/// Manages clinic patient profiles, search filters, archiving, and audit metadata.
/// </summary>
public sealed class PatientService
{
    private readonly IPatientRepository _patients;
    private readonly ISubscriptionRepository _subscriptions;

    public PatientService(IPatientRepository patients, ISubscriptionRepository subscriptions)
    {
        _patients = patients ?? throw new ArgumentNullException(nameof(patients));
        _subscriptions = subscriptions ?? throw new ArgumentNullException(nameof(subscriptions));
    }

    public Task<IReadOnlyList<Patient>> SearchAsync(
        string? searchText,
        ClinicShift? shift,
        bool includeArchived = false,
        CancellationToken ct = default)
    {
        var normalizedQuery = string.IsNullOrWhiteSpace(searchText)
            ? null
            : ClinicValidator.NormalizeDigitsAndTrim(searchText);
        return _patients.SearchAsync(normalizedQuery, shift, includeArchived, ct);
    }

    public Task<Patient?> GetByIdAsync(long id, CancellationToken ct = default)
        => _patients.GetByIdAsync(id, ct);

    public async Task<Patient> CreateAsync(UserAccount actor, Patient patient, CancellationToken ct = default)
    {
        EnsureCanEditPatients(actor);
        ClinicValidator.ValidatePatient(patient, DateTime.Today);

        if (await _patients.GetByNameAsync(patient.FullName, ct) is not null)
        {
            throw new DomainException("اسم المريض مسجل مسبقاً؛ لتعديل بياناته اختر المريض من القائمة.");
        }
        if (await _patients.GetByFileNumberAsync(patient.FileNumber, ct) is not null)
        {
            throw new DomainException("رقم الملف موجود مسبقاً ولا يمكن تكراره.");
        }

        var now = DateTime.UtcNow;
        patient.IsArchived = false;
        patient.CreatedByUser = actor.Username;
        patient.UpdatedByUser = actor.Username;
        patient.CreatedAtUtc = now;
        patient.UpdatedAtUtc = now;

        patient.Id = await _patients.CreateAsync(patient, ct);
        return patient;
    }

    public async Task<Patient> UpdateAsync(UserAccount actor, Patient patient, CancellationToken ct = default)
    {
        EnsureCanEditPatients(actor);
        ClinicValidator.ValidatePatient(patient, DateTime.Today);

        var existing = await _patients.GetByIdAsync(patient.Id, ct)
            ?? throw new DomainException("ملف المريض غير موجود.");

        var byName = await _patients.GetByNameAsync(patient.FullName, ct);
        if (byName is not null && byName.Id != patient.Id)
        {
            throw new DomainException("اسم المريض مسجل لملف آخر بالفعل.");
        }

        var byFile = await _patients.GetByFileNumberAsync(patient.FileNumber, ct);
        if (byFile is not null && byFile.Id != patient.Id)
        {
            throw new DomainException("رقم الملف مسجل لمريض آخر بالفعل.");
        }

        patient.CreatedByUser = existing.CreatedByUser;
        patient.CreatedAtUtc = existing.CreatedAtUtc;
        patient.IsArchived = existing.IsArchived;
        patient.UpdatedByUser = actor.Username;
        patient.UpdatedAtUtc = DateTime.UtcNow;

        await _patients.UpdateAsync(patient, ct);
        return patient;
    }

    public async Task ArchiveAsync(UserAccount actor, long patientId, CancellationToken ct = default)
    {
        EnsureCanEditPatients(actor);
        _ = await _patients.GetByIdAsync(patientId, ct)
            ?? throw new DomainException("ملف المريض غير موجود.");
        await _patients.SetArchivedAsync(patientId, true, actor.Username, DateTime.UtcNow, ct);
    }

    public async Task RestoreAsync(UserAccount actor, long patientId, CancellationToken ct = default)
    {
        EnsureCanEditPatients(actor);
        _ = await _patients.GetByIdAsync(patientId, ct)
            ?? throw new DomainException("ملف المريض غير موجود.");
        await _patients.SetArchivedAsync(patientId, false, actor.Username, DateTime.UtcNow, ct);
    }

    public async Task DeleteAsync(UserAccount actor, long patientId, CancellationToken ct = default)
    {
        EnsureCanEditPatients(actor);
        _ = await _patients.GetByIdAsync(patientId, ct)
            ?? throw new DomainException("ملف المريض غير موجود.");

        var subCount = await _subscriptions.CountByPatientIdAsync(patientId, ct);
        if (subCount > 0)
        {
            throw new DomainException("لا يمكن حذف مريض لديه اشتراكات مسجلة؛ استخدم الأرشفة للحفاظ على السجل المالي.");
        }

        await _patients.DeleteAsync(patientId, ct);
    }

    private static void EnsureCanEditPatients(UserAccount actor)
    {
        if (actor is null)
        {
            throw new ArgumentNullException(nameof(actor));
        }
        if (!actor.HasPermission(UserPermissions.Patients))
        {
            throw new DomainException("ليست لديك صلاحية إدارة ملفات المرضى.");
        }
    }
}
