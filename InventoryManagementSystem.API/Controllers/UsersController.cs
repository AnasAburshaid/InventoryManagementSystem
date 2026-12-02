using System.Security.Claims;
using InventoryManagementSystem.Business.Users.DTOs;
using InventoryManagementSystem.Business.Users.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagementSystem.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public class UsersController : ControllerBase
{
    private readonly UserManagementService _userManagementService;

    public UsersController(UserManagementService userManagementService)
    {
        _userManagementService = userManagementService;
    }

    private string CurrentUserId =>
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? User.FindFirst("sub")?.Value
        ?? string.Empty;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<UserSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<UserSummaryResponse>>> GetAll(CancellationToken ct)
    {
        var users = await _userManagementService.GetAllAsync(ct);
        return Ok(users);
    }

    [HttpPost]
    [ProducesResponseType(typeof(UserSummaryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserSummaryResponse>> Create(
        [FromBody] CreateUserRequest request,
        CancellationToken ct)
    {
        var result = await _userManagementService.CreateAsync(request, CurrentUserId, ct);
        return result.Status switch
        {
            UserManagementStatus.Success when result.Data is not null =>
                StatusCode(StatusCodes.Status201Created, result.Data),
            UserManagementStatus.DuplicateEmail =>
                Conflict(new { message = result.ErrorMessage }),
            UserManagementStatus.InvalidRole or UserManagementStatus.PasswordValidationFailed or UserManagementStatus.InvalidWarehouse =>
                BadRequest(new { message = result.ErrorMessage }),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new { message = "Failed to create user." })
        };
    }

    [HttpPatch("{id}/role")]
    [ProducesResponseType(typeof(UserSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserSummaryResponse>> ChangeGlobalRole(
        string id,
        [FromBody] UpdateUserGlobalRoleRequest request,
        CancellationToken ct)
    {
        var result = await _userManagementService.ChangeGlobalRoleAsync(id, request, CurrentUserId, ct);
        return result.Status switch
        {
            UserManagementStatus.Success when result.Data is not null => Ok(result.Data),
            UserManagementStatus.NotFound => NotFound(new { message = result.ErrorMessage }),
            UserManagementStatus.InvalidRole or UserManagementStatus.CannotModifySelf => BadRequest(new { message = result.ErrorMessage }),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new { message = "Failed to update user role." })
        };
    }

    [HttpPatch("{id}/status")]
    [ProducesResponseType(typeof(UserSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserSummaryResponse>> ChangeStatus(
        string id,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken ct)
    {
        var result = await _userManagementService.ChangeStatusAsync(id, request, CurrentUserId, ct);
        return result.Status switch
        {
            UserManagementStatus.Success when result.Data is not null => Ok(result.Data),
            UserManagementStatus.NotFound => NotFound(new { message = result.ErrorMessage }),
            UserManagementStatus.CannotModifySelf => BadRequest(new { message = result.ErrorMessage }),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new { message = "Failed to update user status." })
        };
    }
}
