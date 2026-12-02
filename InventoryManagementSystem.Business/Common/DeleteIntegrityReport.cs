namespace InventoryManagementSystem.Business.Common;

public sealed class DeleteBlockerItem
{
    public string Entity { get; init; } = string.Empty;
    public int Count { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string ActionRequired { get; init; } = string.Empty;
    public bool IsImmutableHistory { get; init; }
}

public sealed class DeleteIntegrityReport
{
    public bool CanDelete => Blockers.Count == 0;
    public bool CanDeactivateInstead { get; init; }
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<DeleteBlockerItem> Blockers { get; init; } = Array.Empty<DeleteBlockerItem>();
}
