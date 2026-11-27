using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;
using Xunit;

namespace NamaaFinance.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task FirstRunSetup_CreatesAdmin_AndBlocksSecondBootstrap()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();

        Assert.False(await ctx.AuthService.HasAnyUsersAsync());

        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مدير العيادة", "pass1234", "pass1234");
        Assert.True(admin.IsAdmin);
        Assert.Equal(UserPermissions.All, admin.Permissions);
        Assert.True(await ctx.AuthService.HasAnyUsersAsync());

        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.AuthService.RegisterFirstAdminAsync("admin2", "ثاني", "pass1234", "pass1234"));
    }

    [Fact]
    public async Task Authenticate_ValidatesCredentialsAndActiveFlag()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("hesho", "هشام", "secret123", "secret123");

        var loggedIn = await ctx.AuthService.AuthenticateAsync("hesho", "secret123");
        Assert.Equal(admin.Id, loggedIn.Id);

        await Assert.ThrowsAsync<DomainException>(() => ctx.AuthService.AuthenticateAsync("hesho", "wrong"));
        await Assert.ThrowsAsync<DomainException>(() => ctx.AuthService.AuthenticateAsync("unknown", "secret123"));

        var staff = await ctx.AuthService.CreateUserAsync(
            admin, "reception", "استقبال", "123456", "123456",
            isAdmin: false, UserPermissions.Patients | UserPermissions.Subscriptions);

        await ctx.AuthService.UpdateUserAsync(
            admin, staff.Id, "reception", "استقبال", null, null,
            isAdmin: false, UserPermissions.Patients, isActive: false);

        await Assert.ThrowsAsync<DomainException>(() => ctx.AuthService.AuthenticateAsync("reception", "123456"));
    }

    [Fact]
    public async Task ChangeOwnPassword_RequiresCurrentPassword()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin", "مشرف", "oldpass", "oldpass");

        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.AuthService.ChangeOwnPasswordAsync(admin.Id, "wrongpass", "newpass1", "newpass1"));

        await ctx.AuthService.ChangeOwnPasswordAsync(admin.Id, "oldpass", "newpass1", "newpass1");

        await Assert.ThrowsAsync<DomainException>(() => ctx.AuthService.AuthenticateAsync("admin", "oldpass"));
        var loggedIn = await ctx.AuthService.AuthenticateAsync("admin", "newpass1");
        Assert.Equal(admin.Id, loggedIn.Id);
    }

    [Fact]
    public async Task AdminProtection_PreventsRemovingLastActiveAdmin_AndEnforcesPermissions()
    {
        await using var ctx = await ClinicTestContext.CreateAsync();
        var admin = await ctx.AuthService.RegisterFirstAdminAsync("admin1", "مشرف 1", "pass1234", "pass1234");
        var staff = await ctx.AuthService.CreateUserAsync(
            admin, "staff1", "موظف", "pass1234", "pass1234",
            isAdmin: false, UserPermissions.Patients);

        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.AuthService.CreateUserAsync(staff, "x", "x", "1234", "1234", false, UserPermissions.Patients));

        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.AuthService.DeleteUserAsync(admin, admin.Id));

        await Assert.ThrowsAsync<DomainException>(() =>
            ctx.AuthService.UpdateUserAsync(admin, admin.Id, "admin1", "مشرف 1", null, null, isAdmin: false, UserPermissions.All, isActive: true));

        var admin2 = await ctx.AuthService.CreateUserAsync(
            admin, "admin2", "مشرف 2", "pass1234", "pass1234",
            isAdmin: true, UserPermissions.All);

        await ctx.AuthService.DeleteUserAsync(admin2, admin.Id);
        var remaining = await ctx.AuthService.GetAllUsersAsync(admin2);
        Assert.Equal(2, remaining.Count);
    }
}
