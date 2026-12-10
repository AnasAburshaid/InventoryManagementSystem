using System.Data;
using InventoryManagementSystem.Business.Authentication.DTOs;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InventoryManagementSystem.Business.Authentication.Services;

public sealed class ProfileService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    AuthenticationService authentication,
    ApplicationIdentityDbContext identity,
    InventoryDbContext inventory,
    IConfiguration? configuration = null)
{
    public async Task<AccountProfile?> GetAsync(string? userId, CancellationToken cancellationToken)
    {
        var user = await FindActiveUserAsync(userId);
        if (user is null)
            return null;

        return await CreateProfileAsync(user, await users.IsInRoleAsync(user, "Admin"), cancellationToken);
    }

    public async Task<(IdentityResult? Result, UpdateProfileResponse? Response)> UpdateAsync(
        string? userId, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await FindActiveUserAsync(userId);
        if (user is null)
            return (null, null);

        var username = request.Username.Trim();
        var email = request.Email.Trim();
        var displayName = request.DisplayName?.Trim() ?? user.FullName;
        if (request.DisplayName is not null && string.IsNullOrWhiteSpace(displayName))
            return (IdentityResult.Failed(new IdentityError
            {
                Code = "DisplayNameRequired",
                Description = "Enter a display name."
            }), null);

        var emailChanged = email != user.Email;
        var usernameChanged = username != user.UserName;
        var displayNameChanged = !string.Equals(displayName, user.FullName, StringComparison.Ordinal);
        if ((emailChanged || usernameChanged || displayNameChanged) && DemoAccountProtection.IsProtectedDemoEmail(user.Email, configuration))
        {
            return (IdentityResult.Failed(new IdentityError
            {
                Code = "ProtectedDemoAccount",
                Description = "Profile details (display name, username, and email) are locked for shared demo accounts."
            }), null);
        }

        if (emailChanged)
        {
            var passwordCheck = await CheckCurrentPasswordAsync(user, request.CurrentPassword);
            if (!passwordCheck.Succeeded)
                return (passwordCheck, null);
        }

        var result = await SaveAccountAsync(user, username, email, displayName, cancellationToken);
        if (!result.Succeeded)
            return (result, null);

        var roles = (await users.GetRolesAsync(user)).ToArray();
        var profile = await CreateProfileAsync(user, roles.Contains("Admin"), cancellationToken);
        var session = emailChanged ? authentication.CreateSession(user, roles) : null;
        return (result, new UpdateProfileResponse(profile, session));
    }

    public async Task<IdentityResult?> ChangePasswordAsync(string? userId, ChangeProfilePasswordRequest request)
    {
        var user = await FindActiveUserAsync(userId);
        if (user is null)
            return null;

        if (DemoAccountProtection.IsProtectedDemoEmail(user.Email, configuration))
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "ProtectedDemoAccount",
                Description = "Password changes are disabled for shared demo accounts."
            });
        }

        var passwordCheck = await CheckCurrentPasswordAsync(user, request.CurrentPassword);
        return passwordCheck.Succeeded
            ? await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword)
            : passwordCheck;
    }

    private async Task<ApplicationUser?> FindActiveUserAsync(string? userId)
    {
        var user = string.IsNullOrEmpty(userId) ? null : await users.FindByIdAsync(userId);
        return user?.IsActive == true ? user : null;
    }

    private async Task<IdentityResult> CheckCurrentPasswordAsync(ApplicationUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
            return IdentityResult.Failed(new IdentityError
            {
                Code = "CurrentPasswordRequired",
                Description = "Enter your current password to change your email."
            });

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.Succeeded)
            return IdentityResult.Success;

        return IdentityResult.Failed(new IdentityError
        {
            Code = "CurrentPasswordInvalid",
            Description = result.IsLockedOut
                ? "Your account is temporarily locked. Try again later."
                : "The current password could not be verified."
        });
    }

    private async Task<IdentityResult> SaveAccountAsync(
        ApplicationUser user, string username, string email, string displayName, CancellationToken cancellationToken)
    {
        if (user.UserName == username && user.Email == email && user.FullName == displayName)
            return IdentityResult.Success;

        try
        {
            // Keep Identity's uniqueness validation and the update in one transaction.
            // SQL Server's default email index is not unique.
            await using var transaction = identity.Database.IsSqlServer()
                ? await identity.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                : null;

            if (user.Email != email)
            {
                user.EmailConfirmed = false;
                user.SecurityStamp = Guid.NewGuid().ToString();
            }
            user.UserName = username;
            user.Email = email;
            user.FullName = displayName;
            var result = await users.UpdateAsync(user);
            if (transaction is not null && result.Succeeded)
                await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (SqlException exception) when (IsWriteConflict(exception.Number))
        {
            return IdentityResult.Failed(users.ErrorDescriber.ConcurrencyFailure());
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqlException sqlException && IsWriteConflict(sqlException.Number))
        {
            return IdentityResult.Failed(users.ErrorDescriber.ConcurrencyFailure());
        }
    }

    private static bool IsWriteConflict(int errorNumber) => errorNumber is 1205 or 2601 or 2627;

    private async Task<AccountProfile> CreateProfileAsync(
        ApplicationUser user, bool hasGlobalAccess, CancellationToken cancellationToken)
    {
        var assignments = await inventory.WarehouseAssignments.AsNoTracking()
            .Where(assignment => assignment.UserId == user.Id)
            .OrderBy(assignment => assignment.Warehouse.Name)
            .ThenBy(assignment => assignment.WarehouseId)
            .Select(assignment => new ProfileWarehouseAssignment(
                assignment.WarehouseId, assignment.Warehouse.Name, assignment.Role,
                assignment.IsActive, assignment.Warehouse.IsActive))
            .ToListAsync(cancellationToken);

        return new AccountProfile(user.UserName ?? string.Empty, user.Email ?? string.Empty,
            user.FullName, hasGlobalAccess, assignments);
    }
}
