using System.ComponentModel.DataAnnotations;
using InventoryManagementSystem.DataAccess.Enums;

namespace InventoryManagementSystem.Business.Users.DTOs;

public sealed class UserWarehousePermissionDto
{
    public Guid AssignmentId { get; set; }
    public Guid WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public string WarehouseCode { get; set; } = string.Empty;
    public WarehouseAssignmentRole Role { get; set; }
    public bool IsActive { get; set; }
    public DateTime AssignedAt { get; set; }
}

public sealed class UserSummaryResponse
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string GlobalRole { get; set; } = "Employee";
    public IReadOnlyCollection<UserWarehousePermissionDto> WarehouseAssignments { get; set; } = Array.Empty<UserWarehousePermissionDto>();
}

public sealed class InitialWarehouseAssignmentDto
{
    [Required]
    public Guid WarehouseId { get; set; }

    public WarehouseAssignmentRole Role { get; set; } = WarehouseAssignmentRole.Employee;
}

public sealed class CreateUserRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    public string GlobalRole { get; set; } = "Employee";

    public List<InitialWarehouseAssignmentDto>? InitialAssignments { get; set; }
}

public sealed class UpdateUserGlobalRoleRequest
{
    [Required]
    public string GlobalRole { get; set; } = "Employee";
}

public sealed class UpdateUserStatusRequest
{
    public bool IsActive { get; set; }
}
