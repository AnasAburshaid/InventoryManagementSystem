# Purchase Order Agent

Phase 1 prepares purchase order proposals from the AI Assistant. An Administrator or a Supervisor or Manager assigned to the selected warehouse can approve a proposal to create a draft. Preparation reads existing inventory and purchasing data. Chat messages cannot approve a proposal.

## Local setup

Apply the additive schema script to the same development inventory database used by the API. From the repository root:

```powershell
sqlcmd -S lpc:localhost -E -C -d InventoryWarehouseManagementDB -b -i scripts/add_purchase_order_proposal_outcome.sql
```

The repository has no inventory EF migration baseline. Apply the reviewed SQL change through the normal database deployment process for each target. The API does not apply it on startup. A replicated API deployment needs a persistent, shared ASP.NET Core Data Protection key ring so each instance can open proposal credentials issued by the others. Protect those keys and retain them while approvals and retries remain possible.

## Try it

Open **AI Assistant** and ask **Find products with no stock in the Meat category at Amman Central DC and prepare a purchase order.** Use an existing category, SKU, or warehouse code when clarification is needed.

The proposal shows the historical supplier price, any recorded available-to-promise stock, and the current warehouse stock position. The reorder calculation uses active warehouse settings, outstanding confirmed sales, and incoming ordered or partially received purchase quantities. Missing explicit quantities or prices can be supplied in **Edit proposal**. A manually overridden price requires a reason. A proposal has one supplier, so different suppliers can produce separate cards. Every card has its own approval.

Review the exact revision, then select **Approve and create draft**. Proposals expire after 15 minutes. Edits require approval of the new revision. If stock or supplier terms change, ask for a fresh proposal. A repeated successful approval returns the same draft. The existing purchase order screen handles any subsequent order actions.

The approval record deliberately retains the draft ID even if the draft is later deleted through the manual workflow. That prevents an old approval from creating the draft again. The SQL Server tests use the dedicated local `InventoryManagementSystem_Agent_TestDb` database.

When OpenRouter rate-limits the primary model, the client tries `nvidia/nemotron-3.5-super-vl:free` once. A streaming reply can switch before it delivers text or tool calls. Both models are subject to OpenRouter's account-wide free-model daily quota.

