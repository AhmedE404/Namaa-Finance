using System.Globalization;
using System.Text;
using NamaaFinance.Core.Models;

namespace NamaaFinance.Core.Validation;

/// <summary>
/// Represents a domain validation error safe to display directly to the user.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }
}

/// <summary>
/// Validation and numeral normalization helpers for clinic entities.
/// </summary>
public static class ClinicValidator
{
    private static readonly DateTime MinValidBirthDate = new(1900, 1, 1);

    /// <summary>
    /// Normalizes Arabic-Indic digits to ASCII digits and trims surrounding whitespace.
    /// </summary>
    public static string NormalizeDigitsAndTrim(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (ch is >= '\u0660' and <= '\u0669')
            {
                sb.Append((char)('0' + (ch - '\u0660')));
            }
            else if (ch is >= '\u06F0' and <= '\u06F9')
            {
                sb.Append((char)('0' + (ch - '\u06F0')));
            }
            else
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    public static string EscapeLikePattern(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        return input
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }

    public static bool TryParseNonNegativeAmount(string? raw, out decimal result)
    {
        var normalized = NormalizeDigitsAndTrim(raw).Replace('٫', '.');
        if (string.IsNullOrEmpty(normalized))
        {
            result = 0m;
            return false;
        }

        if (!normalized.Contains('.', StringComparison.Ordinal))
        {
            var commaIndex = normalized.IndexOf(',');
            if (commaIndex >= 0
                && commaIndex == normalized.LastIndexOf(',')
                && normalized.Length - commaIndex - 1 is 1 or 2)
            {
                normalized = normalized.Replace(',', '.');
            }
        }

        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands;
        return decimal.TryParse(normalized, styles, CultureInfo.InvariantCulture, out result) && result >= 0m;
    }

    public static bool TryParseNonNegativeInt(string? raw, bool emptyAsZero, out int result)
    {
        var normalized = NormalizeDigitsAndTrim(raw);
        if (string.IsNullOrEmpty(normalized))
        {
            result = 0;
            return emptyAsZero;
        }

        return int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) && result >= 0;
    }

    public static string? NormalizeOptionalPhone(string? input, string fieldLabel)
    {
        var normalized = NormalizeDigitsAndTrim(input);
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        ValidatePhoneFormat(normalized, fieldLabel);
        return normalized;
    }

    public static string ValidateRequiredPhone(string? input, string fieldLabel)
    {
        var normalized = NormalizeDigitsAndTrim(input);
        if (string.IsNullOrEmpty(normalized))
        {
            throw new DomainException($"لا يمكن ترك حقل {fieldLabel} فارغاً.");
        }

        ValidatePhoneFormat(normalized, fieldLabel);
        return normalized;
    }

    private static void ValidatePhoneFormat(string phone, string fieldLabel)
    {
        var digitCount = 0;
        foreach (var ch in phone)
        {
            if (char.IsDigit(ch))
            {
                digitCount++;
            }
            else if (ch != '+' && ch != '-' && ch != ' ')
            {
                throw new DomainException($"حقل {fieldLabel} يجب أن يحتوي على أرقام هاتف صحيحة فقط.");
            }
        }

        if (digitCount < 7 || digitCount > 15)
        {
            throw new DomainException($"رقم {fieldLabel} يجب أن يتكون من 7 إلى 15 رقماً.");
        }
    }

    public static void ValidateUsername(string? username)
    {
        var trimmed = username?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("لا يمكن ترك اسم المستخدم فارغاً.");
        }
        if (trimmed.Length < 2 || trimmed.Length > 50)
        {
            throw new DomainException("اسم المستخدم يجب أن يكون بين حرفين و50 حرفاً.");
        }
    }

    public static void ValidatePasswordPair(string? password, string? confirmPassword, bool isRequired)
    {
        var hasPassword = !string.IsNullOrEmpty(password);
        var hasConfirm = !string.IsNullOrEmpty(confirmPassword);

        if (!hasPassword && !hasConfirm)
        {
            if (isRequired)
            {
                throw new DomainException("لا يمكن ترك كلمة المرور فارغة.");
            }
            return;
        }

        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            throw new DomainException("كلمة المرور وتأكيد كلمة المرور غير متطابقتين.");
        }

        if (password!.Length < 4)
        {
            throw new DomainException("كلمة المرور يجب أن تتكون من 4 أحرف أو أرقام على الأقل.");
        }
    }

    public static void ValidatePatient(Patient patient, DateTime localToday)
    {
        if (patient is null)
        {
            throw new ArgumentNullException(nameof(patient));
        }

        patient.FullName = (patient.FullName ?? string.Empty).Trim();
        patient.FileNumber = NormalizeDigitsAndTrim(patient.FileNumber);
        patient.TariffRegulation = (patient.TariffRegulation ?? string.Empty).Trim();
        patient.Address = (patient.Address ?? string.Empty).Trim();
        patient.Notes = string.IsNullOrWhiteSpace(patient.Notes) ? null : patient.Notes.Trim();

        if (string.IsNullOrWhiteSpace(patient.FullName))
        {
            throw new DomainException("لا يمكن ترك اسم المريض فارغاً.");
        }
        if (string.IsNullOrWhiteSpace(patient.FileNumber))
        {
            throw new DomainException("لا يمكن ترك رقم الملف فارغاً.");
        }

        patient.Mobile1 = ValidateRequiredPhone(patient.Mobile1, "الموبايل 1");
        patient.Mobile2 = NormalizeOptionalPhone(patient.Mobile2, "الموبايل 2");
        patient.Landline = NormalizeOptionalPhone(patient.Landline, "الأرضي");

        if (string.IsNullOrWhiteSpace(patient.TariffRegulation))
        {
            throw new DomainException("يجب إدخال اللائحة.");
        }
        if (string.IsNullOrWhiteSpace(patient.Address))
        {
            throw new DomainException("يجب إدخال العنوان.");
        }
        if (patient.BirthDate.Date < MinValidBirthDate || patient.BirthDate.Date > localToday.Date)
        {
            throw new DomainException("تاريخ الميلاد غير صحيح.");
        }
        if (!Enum.IsDefined(typeof(ClinicShift), patient.Shift))
        {
            throw new DomainException("يجب تحديد الشيفت.");
        }
        if (patient.SessionTypes == SessionTypeFlags.None)
        {
            throw new DomainException("لا يمكن الحفظ دون تحديد نوع واحد على الأقل من أنواع الجلسات.");
        }
    }

    public static void ValidateSubscription(Subscription subscription)
    {
        if (subscription is null)
        {
            throw new ArgumentNullException(nameof(subscription));
        }

        if (subscription.PatientId <= 0)
        {
            throw new DomainException("يجب اختيار المريض أولاً.");
        }

        subscription.StartDate = subscription.StartDate.Date;
        subscription.EndDate = subscription.EndDate.Date;
        subscription.ExtendedEndDate = subscription.ExtendedEndDate.Date;
        subscription.ReceptionistName = (subscription.ReceptionistName ?? string.Empty).Trim();
        subscription.Notes = string.IsNullOrWhiteSpace(subscription.Notes) ? null : subscription.Notes.Trim();

        if (subscription.EndDate < subscription.StartDate)
        {
            throw new DomainException("تاريخ نهاية الاشتراك يجب أن يكون مساوياً أو لاحقاً لتاريخ البداية.");
        }
        if (subscription.PaidAmount < 0)
        {
            throw new DomainException("المبلغ المدفوع لا يمكن أن يكون سالباً.");
        }
        if (subscription.RemainingAmount < 0)
        {
            throw new DomainException("المبلغ الباقي لا يمكن أن يكون سالباً.");
        }
        if (subscription.ExcuseDays < 0)
        {
            throw new DomainException("عدد أيام الاعتذارات لا يمكن أن يكون سالباً.");
        }
        if (subscription.ExtendedEndDate < subscription.EndDate)
        {
            throw new DomainException("تاريخ النهاية بعد الاعتذارات لا يمكن أن يسبق تاريخ النهاية الأصلي.");
        }
        if (!Enum.IsDefined(typeof(SubscriptionType), subscription.Type))
        {
            throw new DomainException("يجب تحديد نوع الاشتراك (عادي أو مكثف).");
        }
        if (string.IsNullOrWhiteSpace(subscription.ReceptionistName))
        {
            throw new DomainException("يجب إدخال اسم موظف الاستقبال.");
        }
    }
}
