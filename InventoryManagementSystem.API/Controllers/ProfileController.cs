using InventoryManagementSystem.Business.Authentication.DTOs;
using InventoryManagementSystem.Business.Authentication.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Authorize]
[Route("api/auth/me")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(ProfileService profiles) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AccountProfile>> GetAsync(CancellationToken cancellationToken)
    {
        var profile = await profiles.GetAsync(WarehouseAccess.UserId(User), cancellationToken);
        return profile is null ? Forbid() : Ok(profile);
    }

    [HttpPut]
    public async Task<ActionResult<UpdateProfileResponse>> UpdateAsync(
        UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var (result, response) = await profiles.UpdateAsync(WarehouseAccess.UserId(User), request, cancellationToken);
        return response is not null ? Ok(response) : ProfileError(result);
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePasswordAsync(ChangeProfilePasswordRequest request)
    {
        var result = await profiles.ChangePasswordAsync(WarehouseAccess.UserId(User), request);
        return result?.Succeeded == true ? NoContent() : ProfileError(result);
    }

    private ActionResult ProfileError(IdentityResult? result)
    {
        if (result is null)
            return Forbid();

        var errors = result.Errors.ToArray();
        var descriptions = errors.Select(error => error.Code == "ConcurrencyFailure"
            ? "Your account information changed. Refresh the page and try again."
            : error.Description).ToArray();
        return errors.Any(error => error.Code is "DuplicateUserName" or "DuplicateEmail" or "ConcurrencyFailure")
            ? Conflict(new { errors = descriptions })
            : BadRequest(new { errors = descriptions });
    }
}
