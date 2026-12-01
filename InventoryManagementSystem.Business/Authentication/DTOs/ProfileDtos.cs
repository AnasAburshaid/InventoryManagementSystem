using System.ComponentModel.DataAnnotations;
using InventoryManagementSystem.DataAccess.Enums;

namespace InventoryManagementSystem.Business.Authentication.DTOs;

public sealed record AccountProfile(
    string Username,
    string Email,
    string DisplayName,
    bool HasGlobalAccess,
    IReadOnlyList<ProfileWarehouseAssignment> WarehouseAssignments);

public sealed record ProfileWarehouseAssignment(
    Guid WarehouseId,
    string WarehouseName,
    WarehouseAssignmentRole Role,
    bool IsActive,
    bool IsWarehouseActive);

public sealed class UpdateProfileRequest
{
    [Required, StringLength(256)]
    public string Username { get; init; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [StringLength(150)]
    public string? DisplayName { get; init; }

    public string? CurrentPassword { get; init; }
}

public sealed class ChangeProfilePasswordRequest
{
    [Required]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    public string NewPassword { get; init; } = string.Empty;
}

public sealed record UpdateProfileResponse(AccountProfile Profile, LoginResponse? Session);
