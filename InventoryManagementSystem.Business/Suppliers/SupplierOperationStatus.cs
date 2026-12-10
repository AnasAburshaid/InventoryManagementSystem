namespace InventoryManagementSystem.Business.Suppliers;

public enum SupplierOperationStatus
{
    Success,
    NotFound,
    DuplicateEmail,
    InvalidPhone,
    InvalidEmail,
    HasDependencies
}