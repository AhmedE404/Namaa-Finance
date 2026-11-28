using NamaaFinance.Core.Models;
using NamaaFinance.Core.Services;
using NamaaFinance.Core.Validation;
using Xunit;

namespace NamaaFinance.Tests;

public sealed class PatientAndSubscriptionTests
{
    private static Patient BuildSamplePatient(string name = "يوسف أحمد", string fileNo = "101", ClinicShift shift = ClinicShift.SaturdayMorning)
        => new()
        {
            FullName = name,
            FileNumber = fileNo,
            Mobile1 = "٠١٠١٢٣٤٥٦٧٨",
            Mobile2 = null,
            Landline = null,
            TariffRegulation = "لائحة أ",
            Address = "الزقازيق",
            BirthDate = new DateTime(2018, 5, 10),
            Shift = shift,
            SessionTypes = SessionTypeFlags.Language | SessionTypeFlags.SensoryIntegration | SessionTypeFlags.OccupationalTherapy
        };

    [Fact]
    public async Task PatientCrud_NormalizesArabicDigits_AllowsOptionalPhonesOnEdit_AndBlocksDuplicates()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مشرف", "pass1234", "pass1234");

        var created = await ctx.PatientService.CreateAsync(admin, BuildSamplePatient());
        Assert.Equal("01012345678", created.Mobile1);
        Assert.Null(created.Mobile2);
        Assert.Null(created.Landline);
        Assert.Equal(3, created.SessionCount);

        // Editing with optional Mobile2 and Landline left null must succeed
        created.Address = "المنصورة";
        var updated = await ctx.PatientService.UpdateAsync(admin, created);
        Assert.Equal("المنصورة", updated.Address);
        Assert.Equal("admin", updated.UpdatedByUser);

        // Duplicate name or duplicate file number must fail
        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.PatientService.CreateAsync(admin, BuildSamplePatient("يوسف أحمد", "102")));
        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.PatientService.CreateAsync(admin, BuildSamplePatient("عمر خالد", "101")));
    }

    [Fact]
    public async Task PatientSearchAndArchive_PreservesFinancialIntegrity()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مشرف", "pass1234", "pass1234");

        var p1 = await ctx.PatientService.CreateAsync(admin, BuildSamplePatient("سلمى محمود", "201", ClinicShift.SaturdayEvening));
        var p2 = await ctx.PatientService.CreateAsync(admin, BuildSamplePatient("آدم طارق", "202", ClinicShift.SundayMorning));

        var satEven = await ctx.PatientService.SearchAsync(null, ClinicShift.SaturdayEvening);
        Assert.Single(satEven);
        Assert.Equal(p1.Id, satEven[0].Id);

        await ctx.SubscriptionService.CreateAsync(admin, new Subscription
        {
            PatientId = p1.Id,
            StartDate = new DateTime(2026, 11, 1),
            EndDate = new DateTime(2026, 11, 30),
            ExcuseDays = 2,
            ExtendedEndDate = SubscriptionService.CalculateExtendedEndDate(new DateTime(2026, 11, 30), 2),
            PaidAmount = 1500m,
            RemainingAmount = 300m,
            Type = SubscriptionType.Intensive,
            ReceptionistName = "منى"
        });

        // Cannot hard-delete patient with existing subscription
        await Assert.ThrowsAsync<DomainException>(() => ctx.PatientService.DeleteAsync(admin, p1.Id));

        // Can archive and restore
        await ctx.PatientService.ArchiveAsync(admin, p1.Id);
        Assert.Single(await ctx.PatientService.SearchAsync(null, null, includeArchived: false));
        Assert.Equal(2, (await ctx.PatientService.SearchAsync(null, null, includeArchived: true)).Count);

        await ctx.PatientService.RestoreAsync(admin, p1.Id);

        // Patient without subscriptions can be deleted
        await ctx.PatientService.DeleteAsync(admin, p2.Id);
        Assert.Single(await ctx.PatientService.SearchAsync(null, null, includeArchived: true));
    }

    [Fact]
    public async Task Subscriptions_KeepPatientLinkAfterRename_ComputeReports_AndExportSafeCsv()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مشرف", "pass1234", "pass1234");

        var patient = await ctx.PatientService.CreateAsync(admin, BuildSamplePatient("مريم علي", "301", ClinicShift.SundayEvening));

        var sub = await ctx.SubscriptionService.CreateAsync(admin, new Subscription
        {
            PatientId = patient.Id,
            StartDate = new DateTime(2026, 11, 1),
            EndDate = new DateTime(2026, 11, 25),
            ExcuseDays = 3,
            ExtendedEndDate = SubscriptionService.CalculateExtendedEndDate(new DateTime(2026, 11, 25), 3),
            PaidAmount = 1200.50m,
            RemainingAmount = 250.25m,
            Type = SubscriptionType.Regular,
            ReceptionistName = "سارة",
            Notes = "=HYPERLINK(\"bad\")"
        });

        Assert.Equal(new DateTime(2026, 11, 28), sub.ExtendedEndDate);

        // Rename patient and confirm subscription still resolves to updated patient name
        patient.FullName = "مريم علي حسن";
        await ctx.PatientService.UpdateAsync(admin, patient);

        var patientSubs = await ctx.SubscriptionService.GetByPatientIdAsync(patient.Id);
        Assert.Single(patientSubs);
        Assert.Equal("مريم علي حسن", patientSubs[0].PatientName);

        var today = new DateTime(2026, 11, 26);
        Assert.Equal(SubscriptionStatus.ExpiringSoon, patientSubs[0].GetStatus(today, 7));

        var summary = await ctx.SubscriptionService.BuildSummaryAsync(new ReportFilter { OnlyWithRemainingBalance = true }, today, 7);
        Assert.Equal(1, summary.TotalSubscriptions);
        Assert.Equal(1, summary.ExpiringSoonSubscriptions);
        Assert.Equal(1200.50m, summary.TotalPaid);
        Assert.Equal(250.25m, summary.TotalRemaining);

        var csv = CsvReportExporter.BuildSubscriptionsCsv(patientSubs, today, 7);
        Assert.Contains("مريم علي حسن", csv);
        Assert.Contains("\"'=HYPERLINK", csv);

        var summaryFromRows = await ctx.SubscriptionService.BuildSummaryFromSubscriptionsAsync(patientSubs, today, 7);
        Assert.Equal(summary.TotalPaid, summaryFromRows.TotalPaid);
        Assert.Equal(summary.TotalRemaining, summaryFromRows.TotalRemaining);

        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.SubscriptionService.QueryReportsAsync(
                new ReportFilter { FromDate = new DateTime(2026, 12, 1), ToDate = new DateTime(2026, 11, 1) },
                today,
                7));
    }

    [Fact]
    public async Task SearchAndAmountParsing_HandleArabicNumeralsThousandsCommasAndWildcards()
    {
        Assert.True(ClinicValidator.TryParseNonNegativeAmount("1,500", out var parsedThousands));
        Assert.Equal(1500m, parsedThousands);

        Assert.True(ClinicValidator.TryParseNonNegativeAmount("1,500.50", out var parsedMixed));
        Assert.Equal(1500.50m, parsedMixed);

        Assert.True(ClinicValidator.TryParseNonNegativeAmount("١٢٥٠٫٧٥", out var parsedArabic));
        Assert.Equal(1250.75m, parsedArabic);

        Assert.True(ClinicValidator.TryParseNonNegativeAmount("99,5", out var parsedCommaDecimal));
        Assert.Equal(99.5m, parsedCommaDecimal);

        Assert.False(ClinicValidator.TryParseNonNegativeAmount("-10", out _));

        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مشرف", "pass1234", "pass1234");
        await ctx.PatientService.CreateAsync(admin, BuildSamplePatient("حالة % اختبار", "900"));
        await ctx.PatientService.CreateAsync(admin, BuildSamplePatient("حالة عادية", "901"));

        var phoneMatches = await ctx.PatientService.SearchAsync("٠١٠١٢٣", null);
        Assert.Equal(2, phoneMatches.Count);

        var literalWildcardMatches = await ctx.PatientService.SearchAsync("%", null);
        Assert.Single(literalWildcardMatches);
        Assert.Equal("900", literalWildcardMatches[0].FileNumber);
    }
}
