namespace InventoryManagementSystem.Business.WarehouseAssignments;

public enum WarehouseAssignmentOperationStatus
{
    Success,
    NotFound,           
    UserNotFound,
    WarehouseNotFound,
    DuplicateAssignment,
    InvalidRole,
    ProtectedDemoAccount
}
