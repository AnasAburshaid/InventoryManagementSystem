namespace InventoryManagementSystem.Business.Customers;

public enum CustomerOperationStatus
{
    Success,
    NotFound,
    DuplicateEmail,
    InvalidPhone,
    InvalidEmail,
    HasDependencies
}