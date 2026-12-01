namespace InventoryManagementSystem.Business.Assistant.DTOs;

public class AssistantChatResponse
{
    public IReadOnlyList<InventoryManagementSystem.Business.PurchaseOrders.Agent.PurchaseOrderProposal>? Proposals { get; set; }
    public string Reply { get; set; } = string.Empty;
    public List<string> ToolsUsed { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public bool HasError { get; set; }
    public string? ErrorMessage { get; set; }
}
