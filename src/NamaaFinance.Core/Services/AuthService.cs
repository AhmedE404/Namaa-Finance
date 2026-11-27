using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Security;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.Core.Services;

/// <summary>
/// Manages authentication, user provisioning, role permissions, and password updates.
/// </summary>
public sealed class AuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;

    public AuthService(IUserRepository users, IPasswordHasher hasher)
    {
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    }

    public async Task<bool> HasAnyUsersAsync(CancellationToken ct = default)
        => await _users.CountAsync(ct) > 0;

    public async Task<UserAccount> RegisterFirstAdminAsync(
        string username,
        string displayName,
        string password,
        string confirmPassword,
        CancellationToken ct = default)
    {
        if (await _users.CountAsync(ct) > 0)
        {
            throw new DomainException("تم إعداد حساب المدير مسبقاً.");
        }

        ClinicValidator.ValidateUsername(username);
        ClinicValidator.ValidatePasswordPair(password, confirmPassword, isRequired: true);

        var trimmedUser = username.Trim();
        var trimmedDisplay = string.IsNullOrWhiteSpace(displayName) ? trimmedUser : displayName.Trim();
        var (hash, salt) = _hasher.HashPassword(password);
        var now = DateTime.UtcNow;

        var admin = new UserAccount
        {
            Username = trimmedUser,
            DisplayName = trimmedDisplay,
            PasswordHash = hash,
            PasswordSalt = salt,
            IsAdmin = true,
            Permissions = UserPermissions.All,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        admin.Id = await _users.CreateAsync(admin, ct);
        return admin;
    }

    public async Task<UserAccount> AuthenticateAsync(string username, string password, CancellationToken ct = default)
    {
        var trimmedUser = (username ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmedUser))
        {
            throw new DomainException("لا يمكن ترك اسم المستخدم فارغاً.");
        }
        if (string.IsNullOrEmpty(password))
        {
            throw new DomainException("لا يمكن ترك كلمة المرور فارغة.");
        }

        var user = await _users.GetByUsernameAsync(trimmedUser, ct);
        if (user is null)
        {
            throw new DomainException("المستخدم غير موجود، تحقق من اسم المستخدم.");
        }
        if (!user.IsActive)
        {
            throw new DomainException("هذا الحساب معطل، يرجى مراجعة المشرف.");
        }
        if (!_hasher.VerifyPassword(password, user.PasswordHash, user.PasswordSalt))
        {
            throw new DomainException("كلمة المرور غير صحيحة.");
        }

        return user;
    }

    public async Task ChangeOwnPasswordAsync(
        long userId,
        string currentPassword,
        string newPassword,
        string confirmNewPassword,
        CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new DomainException("الحساب غير موجود.");

        if (!_hasher.VerifyPassword(currentPassword ?? string.Empty, user.PasswordHash, user.PasswordSalt))
        {
            throw new DomainException("كلمة المرور الحالية غير صحيحة.");
        }

        ClinicValidator.ValidatePasswordPair(newPassword, confirmNewPassword, isRequired: true);
        var (hash, salt) = _hasher.HashPassword(newPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _users.UpdateAsync(user, ct);
    }

    public async Task<IReadOnlyList<UserAccount>> GetAllUsersAsync(UserAccount actor, CancellationToken ct = default)
    {
        EnsureCanManageUsers(actor);
        return await _users.GetAllAsync(ct);
    }

    public async Task<UserAccount> CreateUserAsync(
        UserAccount actor,
        string username,
        string displayName,
        string password,
        string confirmPassword,
        bool isAdmin,
        UserPermissions permissions,
        CancellationToken ct = default)
    {
        EnsureCanManageUsers(actor);
        ClinicValidator.ValidateUsername(username);
        ClinicValidator.ValidatePasswordPair(password, confirmPassword, isRequired: true);

        if (!isAdmin && permissions == UserPermissions.None)
        {
            throw new DomainException("لا يمكن إضافة مستخدم دون صلاحيات.");
        }

        var trimmedUser = username.Trim();
        var existing = await _users.GetByUsernameAsync(trimmedUser, ct);
        if (existing is not null)
        {
            throw new DomainException("اسم المستخدم موجود مسبقاً.");
        }

        var (hash, salt) = _hasher.HashPassword(password);
        var now = DateTime.UtcNow;
        var user = new UserAccount
        {
            Username = trimmedUser,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? trimmedUser : displayName.Trim(),
            PasswordHash = hash,
            PasswordSalt = salt,
            IsAdmin = isAdmin,
            Permissions = isAdmin ? UserPermissions.All : permissions,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        user.Id = await _users.CreateAsync(user, ct);
        return user;
    }

    public async Task<UserAccount> UpdateUserAsync(
        UserAccount actor,
        long userId,
        string username,
        string displayName,
        string? newPassword,
        string? confirmNewPassword,
        bool isAdmin,
        UserPermissions permissions,
        bool isActive,
        CancellationToken ct = default)
    {
        EnsureCanManageUsers(actor);
        var user = await _users.GetByIdAsync(userId, ct)
            ?? throw new DomainException("المستخدم غير موجود.");

        ClinicValidator.ValidateUsername(username);
        ClinicValidator.ValidatePasswordPair(newPassword, confirmNewPassword, isRequired: false);

        if (!isAdmin && permissions == UserPermissions.None)
        {
            throw new DomainException("لا يمكن حفظ مستخدم دون صلاحيات.");
        }

        var trimmedUser = username.Trim();
        var duplicate = await _users.GetByUsernameAsync(trimmedUser, ct);
        if (duplicate is not null && duplicate.Id != userId)
        {
            throw new DomainException("اسم المستخدم مستخدم لحساب آخر بالفعل.");
        }

        if (user.IsAdmin && user.IsActive && (!isAdmin || !isActive))
        {
            await EnsureAnotherActiveAdminExistsAsync(userId, "لا يمكن إلغاء صلاحية المشرف أو تعطيل آخر حساب مشرف نشط.", ct);
        }

        user.Username = trimmedUser;
        user.DisplayName = string.IsNullOrWhiteSpace(displayName) ? trimmedUser : displayName.Trim();
        user.IsAdmin = isAdmin;
        user.Permissions = isAdmin ? UserPermissions.All : permissions;
        user.IsActive = isActive;
        user.UpdatedAtUtc = DateTime.UtcNow;

        if (!string.IsNullOrEmpty(newPassword))
        {
            var (hash, salt) = _hasher.HashPassword(newPassword);
            user.PasswordHash = hash;
            user.PasswordSalt = salt;
        }

        await _users.UpdateAsync(user, ct);
        return user;
    }

    public async Task DeleteUserAsync(UserAccount actor, long userId, CancellationToken ct = default)
    {
        EnsureCanManageUsers(actor);
        if (actor.Id == userId)
        {
            throw new DomainException("لا يمكنك حذف حسابك الحالي أثناء تسجيل الدخول.");
        }

        var target = await _users.GetByIdAsync(userId, ct)
            ?? throw new DomainException("المستخدم غير موجود.");

        if (target.IsAdmin && target.IsActive)
        {
            await EnsureAnotherActiveAdminExistsAsync(userId, "لا يمكن حذف آخر حساب مشرف نشط في النظام.", ct);
        }

        await _users.DeleteAsync(userId, ct);
    }

    private async Task EnsureAnotherActiveAdminExistsAsync(long excludedUserId, string errorMessage, CancellationToken ct)
    {
        var all = await _users.GetAllAsync(ct);
        var otherActiveAdminCount = all.Count(u => u.Id != excludedUserId && u.IsAdmin && u.IsActive);
        if (otherActiveAdminCount == 0)
        {
            throw new DomainException(errorMessage);
        }
    }

    private static void EnsureCanManageUsers(UserAccount actor)
    {
        if (actor is null)
        {
            throw new ArgumentNullException(nameof(actor));
        }
        if (!actor.HasPermission(UserPermissions.UserManagement))
        {
            throw new DomainException("ليست لديك صلاحية إدارة المستخدمين.");
        }
    }
}
