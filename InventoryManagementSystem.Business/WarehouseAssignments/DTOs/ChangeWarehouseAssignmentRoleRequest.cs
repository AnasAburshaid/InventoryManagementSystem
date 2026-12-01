using InventoryManagementSystem.DataAccess.Enums;

using System.ComponentModel.DataAnnotations;

namespace InventoryManagementSystem.Business.WarehouseAssignments.DTOs;

public class ChangeWarehouseAssignmentRoleRequest
{
    [Required]
    public WarehouseAssignmentRole? Role { get; set; }
}
