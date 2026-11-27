namespace NamaaFinance.Core.Models;

/// <summary>
/// Centralized lookup metadata and formatting helpers for shifts, sessions, subscriptions, and permissions.
/// </summary>
public static class ClinicCatalog
{
    public sealed record ShiftMetadata(ClinicShift Value, string ShortCode, string DisplayName);
    public sealed record SessionMetadata(SessionTypeFlags Value, string DisplayName);
    public sealed record SubscriptionTypeMetadata(SubscriptionType Value, string DisplayName);
    public sealed record PermissionMetadata(UserPermissions Value, string DisplayName);

    public static IReadOnlyList<ShiftMetadata> Shifts { get; } = new[]
    {
        new ShiftMetadata(ClinicShift.SaturdayMorning, "س ص", "س ص — سبت صباحي"),
        new ShiftMetadata(ClinicShift.SaturdayEvening, "س م", "س م — سبت مسائي"),
        new ShiftMetadata(ClinicShift.SundayMorning, "ح ص", "ح ص — أحد صباحي"),
        new ShiftMetadata(ClinicShift.SundayEvening, "ح م", "ح م — أحد مسائي")
    };

    public static IReadOnlyList<SessionMetadata> SessionTypes { get; } = new[]
    {
        new SessionMetadata(SessionTypeFlags.Language, "اللغة"),
        new SessionMetadata(SessionTypeFlags.OccupationalTherapy, "علاج وظيفي"),
        new SessionMetadata(SessionTypeFlags.AcademicArabic, "أكاديمي عربي"),
        new SessionMetadata(SessionTypeFlags.AcademicMath, "أكاديمي حساب"),
        new SessionMetadata(SessionTypeFlags.LanguageAndSkills, "لغة ومهارات"),
        new SessionMetadata(SessionTypeFlags.Skills, "المهارات"),
        new SessionMetadata(SessionTypeFlags.AcademicEnglish, "أكاديمي إنجليزي"),
        new SessionMetadata(SessionTypeFlags.LanguageAndAcademic, "لغة وأكاديمي"),
        new SessionMetadata(SessionTypeFlags.Psychomotor, "النفسي حركي"),
        new SessionMetadata(SessionTypeFlags.AcademicArabicAndMath, "أكاديمي عربي وحساب"),
        new SessionMetadata(SessionTypeFlags.SkillsAndAcademic, "مهارات وأكاديمي"),
        new SessionMetadata(SessionTypeFlags.SensoryIntegration, "تكامل حسي")
    };

    public static IReadOnlyList<SubscriptionTypeMetadata> SubscriptionTypes { get; } = new[]
    {
        new SubscriptionTypeMetadata(SubscriptionType.Regular, "عادي"),
        new SubscriptionTypeMetadata(SubscriptionType.Intensive, "مكثف")
    };

    public static IReadOnlyList<PermissionMetadata> Permissions { get; } = new[]
    {
        new PermissionMetadata(UserPermissions.Patients, "المرضى والملفات"),
        new PermissionMetadata(UserPermissions.Subscriptions, "الاشتراكات والمدفوعات"),
        new PermissionMetadata(UserPermissions.Reports, "التقارير المالية"),
        new PermissionMetadata(UserPermissions.UserManagement, "إدارة المستخدمين")
    };

    public static string GetShiftDisplayName(ClinicShift shift)
    {
        foreach (var item in Shifts)
        {
            if (item.Value == shift)
            {
                return item.DisplayName;
            }
        }
        return shift.ToString();
    }

    public static string GetShiftShortCode(ClinicShift shift)
    {
        foreach (var item in Shifts)
        {
            if (item.Value == shift)
            {
                return item.ShortCode;
            }
        }
        return shift.ToString();
    }

    public static string GetSubscriptionTypeDisplayName(SubscriptionType type)
    {
        foreach (var item in SubscriptionTypes)
        {
            if (item.Value == type)
            {
                return item.DisplayName;
            }
        }
        return type.ToString();
    }

    public static string FormatSessionTypes(SessionTypeFlags flags)
    {
        if (flags == SessionTypeFlags.None)
        {
            return string.Empty;
        }

        var labels = new List<string>();
        foreach (var item in SessionTypes)
        {
            if ((flags & item.Value) == item.Value)
            {
                labels.Add(item.DisplayName);
            }
        }
        return string.Join("، ", labels);
    }

    public static int CountSessionTypes(SessionTypeFlags flags)
    {
        var count = 0;
        foreach (var item in SessionTypes)
        {
            if ((flags & item.Value) == item.Value)
            {
                count++;
            }
        }
        return count;
    }

    public static string FormatPermissions(bool isAdmin, UserPermissions permissions)
    {
        if (isAdmin)
        {
            return "مشرف (كامل الصلاحيات)";
        }

        var labels = new List<string>();
        foreach (var item in Permissions)
        {
            if ((permissions & item.Value) == item.Value)
            {
                labels.Add(item.DisplayName);
            }
        }
        return labels.Count == 0 ? "بدون صلاحيات" : string.Join("، ", labels);
    }
}
