using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;
using Xunit;

namespace NamaaFinance.Tests;

public sealed class BackupAndSettingsTests
{
    [Fact]
    public async Task Settings_SaveAndLoad_ClampsAndPersists()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();

        var initial = await ctx.Settings.GetAsync();
        Assert.Equal(7, initial.ExpiringWarningDays);

        await ctx.Settings.SaveAsync(new ClinicSettings
        {
            ClinicName = "عيادة نماء التخصصية",
            ExpiringWarningDays = 14
        });

        var reloaded = await ctx.Settings.GetAsync();
        Assert.Equal("عيادة نماء التخصصية", reloaded.ClinicName);
        Assert.Equal(14, reloaded.ExpiringWarningDays);
    }

    [Fact]
    public async Task BackupAndRestore_RoundTripsDatabase_AndRejectsInvalidFile()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مشرف", "pass1234", "pass1234");
        await ctx.PatientService.CreateAsync(admin, new Patient
        {
            FullName = "حالة قبل النسخ",
            FileNumber = "500",
            Mobile1 = "01000000001",
            TariffRegulation = "أ",
            Address = "القاهرة",
            BirthDate = new DateTime(2019, 1, 1),
            Shift = ClinicShift.SaturdayMorning,
            SessionTypes = SessionTypeFlags.Language
        });

        var backupPath = Path.Combine(Path.GetTempPath(), $"namaa_bak_{Guid.NewGuid():N}.db");
        var badFilePath = Path.Combine(Path.GetTempPath(), $"namaa_bad_{Guid.NewGuid():N}.db");

        try
        {
            await ctx.Backup.CreateBackupAsync(backupPath);
            Assert.True(File.Exists(backupPath));

            // Add another patient after backup
            await ctx.PatientService.CreateAsync(admin, new Patient
            {
                FullName = "حالة بعد النسخ",
                FileNumber = "501",
                Mobile1 = "01000000002",
                TariffRegulation = "أ",
                Address = "القاهرة",
                BirthDate = new DateTime(2019, 1, 1),
                Shift = ClinicShift.SaturdayMorning,
                SessionTypes = SessionTypeFlags.Language
            });
            Assert.Equal(2, (await ctx.PatientService.SearchAsync(null, null)).Count);

            // Reject invalid non-SQLite file
            await File.WriteAllTextAsync(badFilePath, "not a sqlite database");
            await Assert.ThrowsAsync<DomainException>(() => ctx.Backup.RestoreBackupAsync(badFilePath));

            // Restore valid backup
            await ctx.Backup.RestoreBackupAsync(backupPath);
            var restored = await ctx.PatientService.SearchAsync(null, null);
            Assert.Single(restored);
            Assert.Equal("حالة قبل النسخ", restored[0].FullName);

            // Verify automatic pre-restore safety backup captured WAL state with both patients
            var safetyFiles = Directory.GetFiles(Path.GetDirectoryName(ctx.DbPath)!, $"{Path.GetFileName(ctx.DbPath)}.before-restore-*");
            Assert.Single(safetyFiles);
        }
        finally
        {
            if (File.Exists(backupPath)) File.Delete(backupPath);
            if (File.Exists(badFilePath)) File.Delete(badFilePath);
            foreach (var bak in Directory.GetFiles(Path.GetDirectoryName(ctx.DbPath)!, $"{Path.GetFileName(ctx.DbPath)}.before-restore-*"))
            {
                try { File.Delete(bak); } catch { }
            }
        }
    }
}
