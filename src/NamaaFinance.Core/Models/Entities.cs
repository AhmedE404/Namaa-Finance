namespace NamaaFinance.Core.Models;

/// <summary>
/// Application user account with hashed credentials and module permissions.
/// </summary>
public sealed class UserAccount
{
    public long Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public byte[] PasswordHash { get; set; } = Array.Empty<byte>();
    public byte[] PasswordSalt { get; set; } = Array.Empty<byte>();
    public bool IsAdmin { get; set; }
    public UserPermissions Permissions { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public bool HasPermission(UserPermissions permission)
        => IsAdmin || (Permissions & permission) == permission;

    public string RoleSummary => ClinicCatalog.FormatPermissions(IsAdmin, Permissions);
}

/// <summary>
/// Clinic patient profile record.
/// </summary>
public sealed class Patient
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string FileNumber { get; set; } = string.Empty;
    public string Mobile1 { get; set; } = string.Empty;
    public string? Mobile2 { get; set; }
    public string? Landline { get; set; }
    public string TariffRegulation { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public DateTime BirthDate { get; set; }
    public ClinicShift Shift { get; set; }
    public SessionTypeFlags SessionTypes { get; set; }
    public string? Notes { get; set; }
    public bool IsArchived { get; set; }
    public string CreatedByUser { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string UpdatedByUser { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }

    public string ShiftShortCode => ClinicCatalog.GetShiftShortCode(Shift);
    public string ShiftDisplayName => ClinicCatalog.GetShiftDisplayName(Shift);
    public string SessionTypesSummary => ClinicCatalog.FormatSessionTypes(SessionTypes);
    public int SessionCount => ClinicCatalog.CountSessionTypes(SessionTypes);
}

/// <summary>
/// Patient subscription and payment record.
/// </summary>
public sealed class Subscription
{
    public long Id { get; set; }
    public long PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PatientFileNumber { get; set; } = string.Empty;
    public ClinicShift PatientShift { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public int ExcuseDays { get; set; }
    public DateTime ExtendedEndDate { get; set; }
    public SubscriptionType Type { get; set; }
    public string ReceptionistName { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string CreatedByUser { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string UpdatedByUser { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }

    public decimal TotalAmount => PaidAmount + RemainingAmount;
    public string TypeDisplayName => ClinicCatalog.GetSubscriptionTypeDisplayName(Type);

    public SubscriptionStatus GetStatus(DateTime localToday, int expiringWarningDays = 7)
    {
        var today = localToday.Date;
        var effectiveEnd = ExtendedEndDate.Date;
        if (effectiveEnd < today)
        {
            return SubscriptionStatus.Expired;
        }
        if (effectiveEnd <= today.AddDays(Math.Max(0, expiringWarningDays)))
        {
            return SubscriptionStatus.ExpiringSoon;
        }
        return SubscriptionStatus.Active;
    }

    public string GetStatusLabel(DateTime localToday, int expiringWarningDays = 7)
    {
        return GetStatus(localToday, expiringWarningDays) switch
        {
            SubscriptionStatus.Active => "ساري",
            SubscriptionStatus.ExpiringSoon => "ينتهي قريباً",
            SubscriptionStatus.Expired => "منتهي",
            _ => string.Empty
        };
    }
}

/// <summary>
/// Locally persisted clinic configuration settings.
/// </summary>
public sealed class ClinicSettings
{
    public string ClinicName { get; set; } = "عيادة نماء للتخاطب وتنمية المهارات";
    public int ExpiringWarningDays { get; set; } = 7;
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Filter criteria for querying subscriptions and financial reports.
/// </summary>
public sealed class ReportFilter
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public ClinicShift? Shift { get; set; }
    public SubscriptionType? SubscriptionType { get; set; }
    public bool OnlyWithRemainingBalance { get; set; }
    public bool OnlyExpiringSoon { get; set; }
    public string? SearchText { get; set; }
}

/// <summary>
/// Aggregated patient and financial report metrics.
/// </summary>
public sealed class FinancialSummary
{
    public int TotalPatients { get; set; }
    public int ActivePatients { get; set; }
    public int TotalSubscriptions { get; set; }
    public int ActiveSubscriptions { get; set; }
    public int ExpiringSoonSubscriptions { get; set; }
    public int ExpiredSubscriptions { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal TotalRemaining { get; set; }
    public decimal GrandTotal => TotalPaid + TotalRemaining;
    public IReadOnlyList<BreakdownRow> ByShift { get; set; } = Array.Empty<BreakdownRow>();
    public IReadOnlyList<BreakdownRow> BySubscriptionType { get; set; } = Array.Empty<BreakdownRow>();
}

/// <summary>
/// Aggregated financial totals for a single grouping category.
/// </summary>
public sealed class BreakdownRow
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Paid { get; set; }
    public decimal Remaining { get; set; }
    public decimal Total => Paid + Remaining;
}
