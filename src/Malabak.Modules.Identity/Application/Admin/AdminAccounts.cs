using System.Security.Cryptography;
using Malabak.Modules.Identity.Application.AdminAuth;
using Malabak.Modules.Identity.Application.Authorization;
using Malabak.Modules.Identity.Application.Common;
using Malabak.Modules.Identity.Application.PasswordAuth;
using Malabak.Modules.Identity.Application.Sessions;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Malabak.Modules.Identity.Application.Admin;

public sealed record AdminAccountDto(
    Guid Id, string FullName, string? Email, string PhoneNumber, IReadOnlyList<string> Roles, string Status, bool TwoFactorEnabled,
    bool PhoneNumberConfirmed, DateTime CreatedAtUtc);

public sealed record SystemRoleDto(string Role, bool IsStaffRole, IReadOnlyList<string> Permissions);

public sealed record CreateAdminAccountInput(string? FullName, string? Email, string? PhoneNumber, IReadOnlyList<string>? Roles);

public sealed record UpdateAdminAccountInput(string? FullName, string? PhoneNumber, string? Reason);

public static class AdminAccountErrors
{
    public static readonly Error NotFound = Error.NotFound("AdminAccounts.NotFound", "Admin account not found.");
    public static readonly Error Invalid = Error.Validation("AdminAccounts.Invalid", "Enter a name, a valid phone number and at least one staff role.");
    public static readonly Error InvalidRoles = Error.Validation("AdminAccounts.InvalidRoles", "Choose one or more available staff roles.");
    public static readonly Error EmailInUse = Error.Conflict("AdminAccounts.EmailInUse", "Another account already uses this email.");
    public static readonly Error PhoneInUse = Error.Conflict("AdminAccounts.PhoneInUse", "Another account already uses this phone number.");
    public static readonly Error CannotChangeSelf = Error.Forbidden("AdminAccounts.CannotChangeSelf",
        "You cannot delete your own account, disable it, or remove your own Admin role.");
    public static readonly Error LastAdmin = Error.Conflict("AdminAccounts.LastAdmin", "At least one active Admin must remain.");
    public static readonly Error ReasonRequired = Error.Validation("AdminAccounts.ReasonRequired", "A reason is required for this action.");
    public static readonly Error AlreadyDisabled = Error.Conflict("AdminAccounts.AlreadyDisabled", "The account is already disabled.");
    public static readonly Error NotDisabled = Error.Conflict("AdminAccounts.NotDisabled", "The account is not disabled.");
}

/// <summary>
/// Platform staff accounts and system roles (TASK-713). New staff get no usable password: they receive a phone setup link and
/// must enrol TOTP on first sign-in. Disabling or changing roles revokes sessions so permissions apply immediately, and the
/// last active Admin can never be removed.
/// </summary>
public sealed class AdminAccountService
{
    private readonly IdentityDbContext _dbContext;
    private readonly IPasswordHasher _hasher;
    private readonly IPhoneNumberNormalizer _phones;
    private readonly ISmsAlertService _phoneAlerts;
    private readonly SessionService _sessions;
    private readonly IAuditLog _audit;
    private readonly IClock _clock;
    private readonly string _dashboardUrl;

    public AdminAccountService(
        IdentityDbContext dbContext,
        IPasswordHasher hasher,
        IPhoneNumberNormalizer phones,
        ISmsAlertService phoneAlerts,
        SessionService sessions,
        IAuditLog audit,
        IClock clock,
        IConfiguration configuration)
    {
        _dbContext = dbContext;
        _hasher = hasher;
        _phones = phones;
        _phoneAlerts = phoneAlerts;
        _sessions = sessions;
        _audit = audit;
        _clock = clock;
        _dashboardUrl = (configuration["App:VenueDashboardUrl"] ?? "https://mal3abk-app-venue.vercel.app/venue").TrimEnd('/');
    }

    public static IReadOnlyList<SystemRoleDto> Roles() =>
        RolePermissions.Catalog
            .Select(r => new SystemRoleDto(r.Key, AdminAuthHandlers.AdminRoles.Contains(r.Key), r.Value.Order(StringComparer.Ordinal).ToList()))
            .OrderByDescending(r => r.IsStaffRole).ThenBy(r => r.Role, StringComparer.Ordinal)
            .ToList();

    public async Task<IReadOnlyList<AdminAccountDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var staff = await StaffQuery().AsNoTracking().OrderBy(u => u.FullName).Take(500).ToListAsync(cancellationToken);
        return staff.Select(ToDto).ToList();
    }

    public async Task<Result<AdminAccountDto>> CreateAsync(CreateAdminAccountInput input, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.FullName) || input.FullName.Trim().Length > User.MaxNameLength)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.Invalid);
        }

        string? email = null;
        if (!string.IsNullOrWhiteSpace(input.Email))
        {
            if (!PasswordAuthSupport.TryNormalizeEmail(input.Email, out var normalizedEmail))
            {
                return Result.Failure<AdminAccountDto>(AdminAccountErrors.Invalid);
            }

            email = normalizedEmail;
        }

        var roles = NormalizeRoles(input.Roles);
        if (roles is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.InvalidRoles);
        }

        if (string.IsNullOrWhiteSpace(input.PhoneNumber)
            || _phones.Normalize(input.PhoneNumber) is not { IsSuccess: true } normalizedPhone)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.Invalid);
        }
        var phone = normalizedPhone.Value;

        if (email is not null && await _dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email, cancellationToken))
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.EmailInUse);
        }

        if (await _dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.PhoneNumber == phone, cancellationToken))
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.PhoneInUse);
        }

        // Nobody knows this password. The one-time setup link goes to the staff member's phone.
        var unusablePassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var id = Guid.CreateVersion7();
        var user = User.CreateStaff(id, email, phone, _hasher.Hash(unusablePassword), input.FullName.Trim(), roles[0], _clock.UtcNow);
        foreach (var role in roles.Skip(1))
        {
            user.AddRole(role);
        }

        _dbContext.Users.Add(user);
        var (rawToken, tokenHash) = PasswordAuthSupport.NewActionToken();
        _dbContext.UserActionTokens.Add(UserActionToken.Create(user.Id, UserActionTokenPurpose.PasswordReset, tokenHash, _clock.UtcNow));
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _phoneAlerts.SendSecurityAlertAsync(phone,
            SecurityAlert.AdminAccountSetup($"{_dashboardUrl}/reset-password?token={rawToken}"), cancellationToken);

        await _audit.RecordAsync(new AuditEntry("admin.account.created", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            After: new { user.FullName, PhoneNumber = PhoneNumberMasker.Mask(phone), HasEmail = email is not null, Roles = roles }), cancellationToken);
        return Result.Success(ToDto(user));
    }

    public async Task<Result<AdminAccountDto>> ReplaceRolesAsync(
        Guid accountId, IReadOnlyList<string>? newRoles, string? reason, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.ReasonRequired);
        }

        var roles = NormalizeRoles(newRoles);
        if (roles is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.InvalidRoles);
        }

        var user = await StaffQuery().FirstOrDefaultAsync(u => u.Id == accountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.NotFound);
        }

        var before = user.Roles.ToList();
        var isCurrentlyAdmin = before.Contains(UserRole.Admin, StringComparer.OrdinalIgnoreCase) || before.Contains(UserRole.SuperAdmin, StringComparer.OrdinalIgnoreCase);
        var willRemainAdmin = roles.Contains(UserRole.Admin) || roles.Contains(UserRole.SuperAdmin);
        var losesAdmin = isCurrentlyAdmin && !willRemainAdmin;
        if (losesAdmin && accountId == adminId)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.CannotChangeSelf);
        }

        if (losesAdmin && !user.IsSuspended && await ActiveAdminCountAsync(cancellationToken) <= 1)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.LastAdmin);
        }

        // Only staff roles are replaced; any non-staff role the person also holds (e.g. Player) is kept.
        foreach (var role in before.Where(AdminAuthHandlers.AdminRoles.Contains))
        {
            user.RemoveRole(role);
        }

        foreach (var role in roles)
        {
            user.AddRole(role);
        }

        user.UpdateSecurityStamp(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        if (accountId != adminId)
        {
            await _sessions.RevokeAllAsync(user.Id, null, "admin_roles_changed", cancellationToken);
        }

        await _audit.RecordAsync(new AuditEntry("admin.account.roles_replaced", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            Before: new { Roles = before }, After: new { Roles = user.Roles.ToList() }, Reason: reason), cancellationToken);
        return Result.Success(ToDto(user));
    }

    public async Task<Result<AdminAccountDto>> UpdateProfileAsync(
        Guid accountId, UpdateAdminAccountInput input, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length < 5)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.ReasonRequired);
        }

        var fullName = input.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > User.MaxNameLength)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.Invalid);
        }

        var user = await StaffQuery().FirstOrDefaultAsync(u => u.Id == accountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.NotFound);
        }

        var beforeName = user.FullName;
        var beforePhone = user.PhoneNumber;
        var phone = beforePhone;
        if (!string.IsNullOrWhiteSpace(input.PhoneNumber) && !string.Equals(input.PhoneNumber.Trim(), beforePhone, StringComparison.Ordinal))
        {
            var normalizedPhone = _phones.Normalize(input.PhoneNumber);
            if (normalizedPhone.IsFailure)
            {
                return Result.Failure<AdminAccountDto>(AdminAccountErrors.Invalid);
            }

            phone = normalizedPhone.Value;
        }

        var phoneChanged = !string.Equals(phone, beforePhone, StringComparison.Ordinal);
        if (phoneChanged && await _dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Id != accountId && u.PhoneNumber == phone, cancellationToken))
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.PhoneInUse);
        }

        user.Rename(fullName, _clock.UtcNow);
        string? setupUrl = null;
        if (phoneChanged)
        {
            user.ReplacePhoneNumberByAdmin(phone, _clock.UtcNow);
            var openTokens = await _dbContext.UserActionTokens
                .Where(t => t.UserId == user.Id
                    && (t.Purpose == UserActionTokenPurpose.PasswordReset || t.Purpose == UserActionTokenPurpose.AdminPhoneSetup)
                    && t.UsedAtUtc == null)
                .ToListAsync(cancellationToken);
            openTokens.ForEach(t => t.MarkUsed(_clock.UtcNow));
            var (rawToken, tokenHash) = PasswordAuthSupport.NewActionToken();
            _dbContext.UserActionTokens.Add(UserActionToken.Create(user.Id, UserActionTokenPurpose.AdminPhoneSetup, tokenHash, _clock.UtcNow));
            setupUrl = $"{_dashboardUrl}/reset-password?token={rawToken}";
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        if (phoneChanged)
        {
            await _sessions.RevokeAllAsync(user.Id, null, "admin_account_phone_changed", cancellationToken);
            await _phoneAlerts.SendSecurityAlertAsync(phone, SecurityAlert.AdminAccountSetup(setupUrl!), cancellationToken);
        }

        await _audit.RecordAsync(new AuditEntry("admin.account.profile_updated", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            Before: new { FullName = beforeName, PhoneNumber = PhoneNumberMasker.Mask(beforePhone) },
            After: new { FullName = user.FullName, PhoneNumber = PhoneNumberMasker.Mask(user.PhoneNumber), PhoneChanged = phoneChanged },
            Reason: input.Reason.Trim()), cancellationToken);
        return Result.Success(ToDto(user));
    }

    public async Task<Result<AdminAccountDto>> RemoveEmailAsync(Guid accountId, string? reason, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.ReasonRequired);
        }

        var user = await StaffQuery().FirstOrDefaultAsync(u => u.Id == accountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.NotFound);
        }

        if (user.Email is null)
        {
            return Result.Success(ToDto(user));
        }

        user.RemoveEmail(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _sessions.RevokeAllAsync(user.Id, null, "admin_account_email_removed", cancellationToken);
        await _audit.RecordAsync(new AuditEntry("admin.account.email_removed", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            Before: new { HasEmail = true }, After: new { HasEmail = false }, Reason: reason.Trim()), cancellationToken);

        return Result.Success(ToDto(user));
    }

    public async Task<Result> DeleteAsync(Guid accountId, string? reason, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
        {
            return Result.Failure(AdminAccountErrors.ReasonRequired);
        }

        if (accountId == adminId)
        {
            return Result.Failure(AdminAccountErrors.CannotChangeSelf);
        }

        var user = await StaffQuery().FirstOrDefaultAsync(u => u.Id == accountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(AdminAccountErrors.NotFound);
        }

        var wasAdmin = user.Roles.Contains(UserRole.Admin, StringComparer.OrdinalIgnoreCase)
            || user.Roles.Contains(UserRole.SuperAdmin, StringComparer.OrdinalIgnoreCase);
        if (wasAdmin && !user.IsSuspended && await ActiveAdminCountAsync(cancellationToken) <= 1)
        {
            return Result.Failure(AdminAccountErrors.LastAdmin);
        }

        var before = new { user.FullName, HasEmail = user.Email is not null, PhoneNumber = PhoneNumberMasker.Mask(user.PhoneNumber) };
        user.RequestDeletion(_clock.UtcNow);
        user.Anonymize(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _sessions.RevokeAllAsync(user.Id, null, "admin_account_deleted", cancellationToken);
        await _audit.RecordAsync(new AuditEntry("admin.account.deleted", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            Before: before, After: new { Deleted = true, PersonalDataRemoved = true }, Reason: reason.Trim()), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<AdminAccountDto>> DisableAsync(Guid accountId, string? reason, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.ReasonRequired);
        }

        if (accountId == adminId)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.CannotChangeSelf);
        }

        var user = await StaffQuery().FirstOrDefaultAsync(u => u.Id == accountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.NotFound);
        }

        if (user.IsSuspended)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.AlreadyDisabled);
        }

        var isAdmin = user.Roles.Contains(UserRole.Admin, StringComparer.OrdinalIgnoreCase) || user.Roles.Contains(UserRole.SuperAdmin, StringComparer.OrdinalIgnoreCase);
        if (isAdmin && await ActiveAdminCountAsync(cancellationToken) <= 1)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.LastAdmin);
        }

        user.Suspend(reason, _clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _sessions.RevokeAllAsync(user.Id, null, "admin_account_disabled", cancellationToken);

        await _audit.RecordAsync(new AuditEntry("admin.account.disabled", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            After: new { Status = AdminUserStatus.Suspended }, Reason: reason), cancellationToken);
        return Result.Success(ToDto(user));
    }

    public async Task<Result<AdminAccountDto>> EnableAsync(Guid accountId, string? reason, Guid adminId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.ReasonRequired);
        }

        var user = await StaffQuery().FirstOrDefaultAsync(u => u.Id == accountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.NotFound);
        }

        if (!user.IsSuspended)
        {
            return Result.Failure<AdminAccountDto>(AdminAccountErrors.NotDisabled);
        }

        user.Reactivate(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _audit.RecordAsync(new AuditEntry("admin.account.enabled", "User", user.Id.ToString("D"), adminId, AuditActorType.Admin,
            After: new { Status = AdminUserStatus.Active }, Reason: reason), cancellationToken);
        return Result.Success(ToDto(user));
    }

    private IQueryable<User> StaffQuery()
    {
        // Union of all staff roles; the role filter is an allow-listed text match (see UserQueries.WithRole).
        var admins = UserQueries.WithRole(_dbContext, UserRole.Admin).Select(u => u.Id);
        var superAdmins = UserQueries.WithRole(_dbContext, UserRole.SuperAdmin).Select(u => u.Id);
        var support = UserQueries.WithRole(_dbContext, UserRole.SupportAgent).Select(u => u.Id);
        var finance = UserQueries.WithRole(_dbContext, UserRole.Finance).Select(u => u.Id);
        var sales = UserQueries.WithRole(_dbContext, UserRole.VenueSales).Select(u => u.Id);
        var marketing = UserQueries.WithRole(_dbContext, UserRole.Marketing).Select(u => u.Id);
        var ids = admins.Union(superAdmins).Union(support).Union(finance).Union(sales).Union(marketing);
        return _dbContext.Users.Where(u => ids.Contains(u.Id));
    }

    private async Task<int> ActiveAdminCountAsync(CancellationToken cancellationToken)
    {
        // Roles is stored as JSON through a value converter. Calling Contains on the converted collection
        // cannot be translated by EF Core for relational providers and made account disable/role changes fail.
        // Reuse the allow-listed SQL role query, then compose the active-account filter in SQL.
        var admins = UserQueries.WithRole(_dbContext, UserRole.Admin).Select(u => u.Id);
        var superAdmins = UserQueries.WithRole(_dbContext, UserRole.SuperAdmin).Select(u => u.Id);
        var adminIds = admins.Union(superAdmins);
        return await _dbContext.Users
            .Where(u => adminIds.Contains(u.Id) && u.SuspendedAtUtc == null && !u.IsDeleted)
            .CountAsync(cancellationToken);
    }

    private static List<string>? NormalizeRoles(IReadOnlyList<string>? roles)
    {
        if (roles is null || roles.Count == 0)
        {
            return null;
        }

        var normalized = new List<string>();
        foreach (var role in roles)
        {
            var canonical = AdminAuthHandlers.AdminRoles.FirstOrDefault(r => string.Equals(r, role?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (canonical is null)
            {
                return null;
            }

            if (!normalized.Contains(canonical))
            {
                normalized.Add(canonical);
            }
        }

        return normalized;
    }

    private static AdminAccountDto ToDto(User u) =>
        new(u.Id, u.FullName, u.Email, u.PhoneNumber, u.Roles.ToList(), AdminUserStatus.Of(u), u.TwoFactorEnabled, u.IsPhoneNumberConfirmed, u.CreatedAtUtc);
}
