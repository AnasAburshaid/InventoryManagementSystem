using System.Security.Claims;
using InventoryManagementSystem.Business.PurchaseOrders.Agent;
using InventoryManagementSystem.Business.SalesOrders.Agent;

namespace InventoryManagementSystem.Business.Assistant.Security;

public class AssistantSecurityContext
{
    public ClaimsPrincipal? Principal { get; set; }
    public List<PurchaseOrderProposal> PurchaseOrderProposals { get; } = [];
    public List<SalesOrderProposal> SalesOrderProposals { get; } = [];
    public string UserId { get; set; } = string.Empty;
    public string? UserEmail { get; set; }
    public bool IsAdmin { get; set; }
    public IReadOnlyDictionary<Guid, string> AssignedWarehouseNames { get; set; } = new Dictionary<Guid, string>();

    internal ClaimsPrincipal AccessPrincipal => Principal ?? new ClaimsPrincipal();
}
