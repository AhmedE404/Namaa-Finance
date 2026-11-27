namespace NamaaFinance.Core.Models;

/// <summary>
/// Bitmask flags controlling per-module access permissions.
/// </summary>
[Flags]
public enum UserPermissions
{
    None = 0,
    Patients = 1 << 0,
    Subscriptions = 1 << 1,
    Reports = 1 << 2,
    UserManagement = 1 << 3,
    All = Patients | Subscriptions | Reports | UserManagement
}

/// <summary>
/// Clinic work shifts.
/// </summary>
public enum ClinicShift
{
    SaturdayMorning = 1,
    SaturdayEvening = 2,
    SundayMorning = 4,
    SundayEvening = 8
}

/// <summary>
/// Bitmask flags representing rehabilitation session types.
/// </summary>
[Flags]
public enum SessionTypeFlags
{
    None = 0,
    Language = 1 << 0,
    OccupationalTherapy = 1 << 1,
    AcademicArabic = 1 << 2,
    Skills = 1 << 3,
    LanguageAndSkills = 1 << 4,
    AcademicMath = 1 << 5,
    Psychomotor = 1 << 6,
    LanguageAndAcademic = 1 << 7,
    AcademicEnglish = 1 << 8,
    SensoryIntegration = 1 << 9,
    SkillsAndAcademic = 1 << 10,
    AcademicArabicAndMath = 1 << 11
}

/// <summary>
/// Subscription plan category.
/// </summary>
public enum SubscriptionType
{
    Regular = 1,
    Intensive = 2
}

/// <summary>
/// Computed validity state of a subscription relative to the current date.
/// </summary>
public enum SubscriptionStatus
{
    Active = 1,
    ExpiringSoon = 2,
    Expired = 3
}
