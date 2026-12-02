namespace InventoryManagementSystem.Business.Warehouses;

public enum WarehouseOperationStatus
{
    Success,
    NotFound,
    DuplicateWarehouse,
    HasDependencies
}