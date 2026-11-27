using System.Globalization;
using System.Text;
using NamaaFinance.Core.Models;

namespace NamaaFinance.Core.Services;

/// <summary>
/// Exports subscription reports to UTF-8 BOM CSV files with spreadsheet formula-injection protection.
/// </summary>
public static class CsvReportExporter
{
    public static string BuildSubscriptionsCsv(
        IEnumerable<Subscription> subscriptions,
        DateTime localToday,
        int expiringWarningDays = 7)
    {
        var sb = new StringBuilder();
        sb.AppendLine("رقم الاشتراك,رقم الملف,اسم المريض,الشيفت,نوع الاشتراك,بداية الاشتراك,نهاية الاشتراك,الاعتذارات,النهاية بعد الاعتذارات,الحالة,المدفوع,الباقي,الإجمالي,موظف الاستقبال,ملاحظات");

        foreach (var sub in subscriptions)
        {
            var fields = new[]
            {
                sub.Id.ToString(CultureInfo.InvariantCulture),
                sub.PatientFileNumber,
                sub.PatientName,
                ClinicCatalog.GetShiftShortCode(sub.PatientShift),
                sub.TypeDisplayName,
                sub.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                sub.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                sub.ExcuseDays.ToString(CultureInfo.InvariantCulture),
                sub.ExtendedEndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                sub.GetStatusLabel(localToday, expiringWarningDays),
                sub.PaidAmount.ToString("0.##", CultureInfo.InvariantCulture),
                sub.RemainingAmount.ToString("0.##", CultureInfo.InvariantCulture),
                sub.TotalAmount.ToString("0.##", CultureInfo.InvariantCulture),
                sub.ReceptionistName,
                sub.Notes ?? string.Empty
            };

            sb.AppendLine(string.Join(",", fields.Select(EscapeCell)));
        }

        return sb.ToString();
    }

    public static async Task WriteSubscriptionsCsvAsync(
        string filePath,
        IEnumerable<Subscription> subscriptions,
        DateTime localToday,
        int expiringWarningDays = 7,
        CancellationToken ct = default)
    {
        var content = BuildSubscriptionsCsv(subscriptions, localToday, expiringWarningDays);
        var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        await File.WriteAllTextAsync(filePath, content, utf8WithBom, ct);
    }

    private static string EscapeCell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && (text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@' || text[0] == '\t' || text[0] == '\r'))
        {
            text = "'" + text;
        }

        if (text.Contains('"') || text.Contains(',') || text.Contains('\n') || text.Contains('\r'))
        {
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
        return text;
    }
}
