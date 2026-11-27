using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.Core.Services;

/// <summary>
/// Manages patient subscriptions, excuse-day extensions, and financial report summaries.
/// </summary>
public sealed class SubscriptionService
{
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IPatientRepository _patients;

    public SubscriptionService(ISubscriptionRepository subscriptions, IPatientRepository patients)
    {
        _subscriptions = subscriptions ?? throw new ArgumentNullException(nameof(subscriptions));
        _patients = patients ?? throw new ArgumentNullException(nameof(patients));
    }

    public static DateTime CalculateExtendedEndDate(DateTime endDate, int excuseDays)
        => endDate.Date.AddDays(Math.Max(0, excuseDays));

    public Task<IReadOnlyList<Subscription>> GetByPatientIdAsync(long patientId, CancellationToken ct = default)
        => _subscriptions.GetByPatientIdAsync(patientId, ct);

    public Task<IReadOnlyList<Subscription>> QueryReportsAsync(
        ReportFilter filter,
        DateTime localToday,
        int expiringWarningDays = 7,
        CancellationToken ct = default)
    {
        var effectiveFilter = filter ?? new ReportFilter();
        if (effectiveFilter.FromDate.HasValue && effectiveFilter.ToDate.HasValue
            && effectiveFilter.FromDate.Value.Date > effectiveFilter.ToDate.Value.Date)
        {
            throw new DomainException("تاريخ البداية في الفلتر يجب أن يكون أسبق من أو مساوياً لتاريخ النهاية.");
        }

        return _subscriptions.QueryAsync(effectiveFilter, localToday, expiringWarningDays, ct);
    }

    public async Task<Subscription> CreateAsync(UserAccount actor, Subscription subscription, CancellationToken ct = default)
    {
        EnsureCanManageSubscriptions(actor);
        ClinicValidator.ValidateSubscription(subscription);

        var patient = await _patients.GetByIdAsync(subscription.PatientId, ct)
            ?? throw new DomainException("المريض المختار غير موجود.");
        if (patient.IsArchived)
        {
            throw new DomainException("لا يمكن إضافة اشتراك لملف مريض مؤرشف؛ يرجى استعادة الملف أولاً.");
        }

        var now = DateTime.UtcNow;
        subscription.PatientName = patient.FullName;
        subscription.PatientFileNumber = patient.FileNumber;
        subscription.PatientShift = patient.Shift;
        subscription.CreatedByUser = actor.Username;
        subscription.UpdatedByUser = actor.Username;
        subscription.CreatedAtUtc = now;
        subscription.UpdatedAtUtc = now;

        subscription.Id = await _subscriptions.CreateAsync(subscription, ct);
        return subscription;
    }

    public async Task<Subscription> UpdateAsync(UserAccount actor, Subscription subscription, CancellationToken ct = default)
    {
        EnsureCanManageSubscriptions(actor);
        ClinicValidator.ValidateSubscription(subscription);

        var existing = await _subscriptions.GetByIdAsync(subscription.Id, ct)
            ?? throw new DomainException("سجل الاشتراك غير موجود.");

        var patient = await _patients.GetByIdAsync(subscription.PatientId, ct)
            ?? throw new DomainException("المريض المختار غير موجود.");

        subscription.PatientName = patient.FullName;
        subscription.PatientFileNumber = patient.FileNumber;
        subscription.PatientShift = patient.Shift;
        subscription.CreatedByUser = existing.CreatedByUser;
        subscription.CreatedAtUtc = existing.CreatedAtUtc;
        subscription.UpdatedByUser = actor.Username;
        subscription.UpdatedAtUtc = DateTime.UtcNow;

        await _subscriptions.UpdateAsync(subscription, ct);
        return subscription;
    }

    public async Task DeleteAsync(UserAccount actor, long subscriptionId, CancellationToken ct = default)
    {
        EnsureCanManageSubscriptions(actor);
        _ = await _subscriptions.GetByIdAsync(subscriptionId, ct)
            ?? throw new DomainException("سجل الاشتراك غير موجود.");
        await _subscriptions.DeleteAsync(subscriptionId, ct);
    }

    public async Task<FinancialSummary> BuildSummaryAsync(
        ReportFilter filter,
        DateTime localToday,
        int expiringWarningDays = 7,
        CancellationToken ct = default)
    {
        var subs = await QueryReportsAsync(filter, localToday, expiringWarningDays, ct);
        return await BuildSummaryFromSubscriptionsAsync(subs, localToday, expiringWarningDays, ct);
    }

    public async Task<FinancialSummary> BuildSummaryFromSubscriptionsAsync(
        IReadOnlyList<Subscription> subs,
        DateTime localToday,
        int expiringWarningDays = 7,
        CancellationToken ct = default)
    {
        var allPatients = await _patients.SearchAsync(null, null, includeArchived: true, ct);

        var activeCount = 0;
        var expiringCount = 0;
        var expiredCount = 0;
        decimal totalPaid = 0;
        decimal totalRemaining = 0;

        foreach (var sub in subs)
        {
            totalPaid += sub.PaidAmount;
            totalRemaining += sub.RemainingAmount;
            switch (sub.GetStatus(localToday, expiringWarningDays))
            {
                case SubscriptionStatus.Active:
                    activeCount++;
                    break;
                case SubscriptionStatus.ExpiringSoon:
                    expiringCount++;
                    break;
                case SubscriptionStatus.Expired:
                    expiredCount++;
                    break;
            }
        }

        var byShift = ClinicCatalog.Shifts
            .Select(s =>
            {
                var matching = subs.Where(x => x.PatientShift == s.Value).ToList();
                return new BreakdownRow
                {
                    Label = s.DisplayName,
                    Count = matching.Count,
                    Paid = matching.Sum(x => x.PaidAmount),
                    Remaining = matching.Sum(x => x.RemainingAmount)
                };
            })
            .ToList();

        var byType = ClinicCatalog.SubscriptionTypes
            .Select(t =>
            {
                var matching = subs.Where(x => x.Type == t.Value).ToList();
                return new BreakdownRow
                {
                    Label = t.DisplayName,
                    Count = matching.Count,
                    Paid = matching.Sum(x => x.PaidAmount),
                    Remaining = matching.Sum(x => x.RemainingAmount)
                };
            })
            .ToList();

        return new FinancialSummary
        {
            TotalPatients = allPatients.Count,
            ActivePatients = allPatients.Count(p => !p.IsArchived),
            TotalSubscriptions = subs.Count,
            ActiveSubscriptions = activeCount,
            ExpiringSoonSubscriptions = expiringCount,
            ExpiredSubscriptions = expiredCount,
            TotalPaid = totalPaid,
            TotalRemaining = totalRemaining,
            ByShift = byShift,
            BySubscriptionType = byType
        };
    }

    private static void EnsureCanManageSubscriptions(UserAccount actor)
    {
        if (actor is null)
        {
            throw new ArgumentNullException(nameof(actor));
        }
        if (!actor.HasPermission(UserPermissions.Subscriptions))
        {
            throw new DomainException("ليست لديك صلاحية إدارة الاشتراكات والمدفوعات.");
        }
    }
}
