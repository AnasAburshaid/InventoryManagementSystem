namespace InventoryManagementSystem.DataAccess.Entities;

public class PurchaseOrderProposalOutcome
{
    public Guid Id { get; set; }
    public int Revision { get; set; }
    public bool Cancelled { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public string? EditFingerprint { get; set; }
    public string? RevisionToken { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

