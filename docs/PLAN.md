# Stockly — Business Domain Correction & System Design Refactoring Plan

> **Scope & Status:** Analysis & architectural planning deliverable derived from `docs/TASK.md` and direct inspection of the Stockly codebase. No application source code or database migrations were modified while producing this plan.

---

## A. Executive Summary

### Business Problem & Incorrect Assumptions in the Current Design
Stockly is a Clean Architecture (`API` / `Business` / `DataAccess`) multi-warehouse inventory and business operations system built on ASP.NET Core, EF Core (SQL Server / Azure SQL), and React. While its core **warehouse inventory ledger** (`StockMovement`), **warehouse RBAC** (`WarehouseAssignment`), and **sales fulfillment** (`SalesOrder` / `SalesOrderLine`) follow sound operational principles, the current implementation embeds three major domain modeling flaws:

1. **External Supplier Stock Treated as Company-Controlled Inventory (`SupplierStockMovement`):**
   - `InventoryDbContext` maintains a `SupplierStockMovements` table (`SupplierStockMovementType`: `ExternalReplenishment`, `OrderReserved`, `OrderReleased`, `OrderFulfilledToWarehouse`, `AdjustmentIn`, `AdjustmentOut`) managed via `SupplierStockService` and `SupplierStockController`.
   - `PurchaseOrderService.SubmitAsync` **hard-blocks** submitting a Purchase Order (`Draft -> Ordered`) unless the supplier has sufficient virtual `AvailableToPromiseQuantity` inside Stockly's own database (`ReserveStockForPurchaseOrderAsync`).
   - `StockMovementService` (direct `Purchase` movements with a `SupplierId`) also hard-blocks on `SupplierStockService.GetProductStockSummaryAsync` and writes `OrderFulfilledToWarehouse` with a `"DIRECT-RECEIPT"` string hack.
   - In reality, an external supplier's warehouse stock is neither owned by the subscribing organization nor reliably synchronized with Stockly. Treating `SupplierStockMovement.UnitCost` on `ExternalReplenishment` as supplier cost—and letting `RecordReplenishmentAsync` silently overwrite `SupplierProduct.LastPurchasePrice`—conflates external vendor production batches with the organization's commercial purchasing terms.
2. **Missing Explicit `GoodsReceipt` Document & PO Receiving/Validation Gaps:**
   - Receiving a Purchase Order (`PurchaseOrderService.ReceiveGoodsAsync`) currently mutates `PurchaseOrderLine.QuantityReceived` and appends `StockMovement` rows with encoded `ReferenceId` strings (`{PoNumber}#L{Line}#DOC#{docRef}`), without a first-class `GoodsReceipt` / `GoodsReceiptLine` audit document or DB-level idempotency/concurrency protection.
   - `PurchaseOrderService.UpdateAsync` bypasses both supplier capability and warehouse category restriction checks when replacing Draft lines, `ReceiveGoodsAsync` allows duplicate `PurchaseOrderLineId` entries in a single request to bypass over-receiving checks, and direct `Purchase` movements in `StockMovementService` carry no `UnitCost`, distorting `AnalyticsService.GetWarehouseInventoryAsync` (`AverageInventoryCost`).
3. **Single-Company, Multi-Warehouse Architecture (Confirmed Decision — Option A):**
   - Stockly is operated by **one subscribing company** running multiple warehouses with per-warehouse RBAC (`WarehouseAssignment`).
   - All 31 tables (24 Inventory + 7 Identity) and global unique indexes (`Product.SKU`, `Category.Name`, `Brand.Name`, `Warehouse.Code`, `PurchaseOrder.PurchaseOrderNumber`, `SalesOrder.SalesOrderNumber`) intentionally operate within a single company boundary.
   - Multi-tenancy (`Organization`/`Tenant` entities, `OrganizationId`/`TenantId` columns, tenant query filters, or tenant-scoped auth) is **explicitly out of scope** for this refactoring.

### Intended Target System
The refactored Stockly will:
- **Remove internal tracking of external supplier inventory** (`SupplierStockMovement` / ATP blocking), preserving `Supplier`, `SupplierCategoryCapability` / `SupplierBrandCapability` (optional sourcing filters), and `SupplierProduct` strictly as **commercial vendor catalog & pricing terms** (`SupplierProduct` ≠ supplier-owned stock).
- **Establish a clean Procurement & Receiving workflow** (`PurchaseOrder` `Draft -> Ordered -> PartiallyReceived / Received / Cancelled` + explicit `GoodsReceipt` / `GoodsReceiptLine` documents) where warehouse inventory increases **only** upon physical Goods Receipt via the `StockMovement` ledger, with strict over-receiving, duplicate-receipt, and concurrency guards.
- **Preserve the append-only `StockMovement` ledger**, `SalesOrder` fulfillment workflow, and **single-company multi-warehouse RBAC** (`Admin` global company admin + per-warehouse `WarehouseAssignment`), while fixing pricing fallback leaks (`SalesOrderService` / `StockMovementService` falling back to `SupplierProducts.LastPurchasePrice` for customer selling prices).
- **Keep clean service/context boundaries** so future multi-tenant evolution remains possible without introducing speculative tenant abstractions or premature complexity today.

---

## B. Existing System Analysis

### B.1 Persistence, Entities & Database Relationships
- **Contexts:**
  - `InventoryManagementSystem.DataAccess/Identity/ApplicationIdentityDbContext.cs`: 7 ASP.NET Core Identity tables (`AspNetUsers` with `FullName`, `CreatedAt`, `IsActive`; `AspNetRoles` seeded with `"Admin"`, `"WarehouseManager"`, `"Employee"` in `IdentitySeeder.cs`). Has 3 EF Core migrations under `Identity/Migrations/`.
  - `InventoryManagementSystem.DataAccess/Persistence/InventoryDbContext.cs`: **24 entities / tables**, **0 EF Core migrations**. Schema is provisioned via `Database/init_azure_sql_schema.sql` (generated by `DeploymentPreparationTests.cs`) and `Program.cs` does not run `MigrateAsync()` or `EnsureCreated()` at startup.
- **24 Domain Entities (`InventoryManagementSystem.DataAccess/Entities/`):**
  - *Catalog & Master Data:* `Product` (`SKU` globally unique, `CategoryId`, `BrandId?`, `UnitOfMeasureId`, `SellingPrice`, `ReorderThreshold`), `Category`, `Brand`, `UnitOfMeasure`, `AdjustmentReason`.
  - *Facilities & Ledger:* `Warehouse` (`Code` globally unique, `CanAcceptAllCategories`), `WarehouseAssignment` (`UserId`, `WarehouseId`, `Role` enum `Employee=0 < Supervisor=1 < Manager=2`), `WarehouseCategoryRestriction`, `WarehouseProductSetting` (`ReorderPoint`, `TargetStockLevel`, `MinOrderQuantity`, `SellingPrice?`), `StockMovement` (`MovementType` string: `Purchase`, `Sale`, `AdjustmentIn`, `AdjustmentOut`, `TransferIn`, `TransferOut`; always positive `Quantity`; optional `LinkedMovementId` self-FK; **no `UnitCost` column**), `StockCountSession`, `StockCountItem`, `AuditLog`.
  - *Suppliers & Procurement:* `Supplier` (`CanSupplyAllCategories`, `CanSupplyAllBrands`), `SupplierCategoryCapability`, `SupplierBrandCapability`, `SupplierProduct` (`SupplierProductCode`, `LastPurchasePrice`, `LeadTimeDays`, `IsPreferred` with global filtered unique index `UX_SupplierProduct_SinglePreferredPerProduct`), `SupplierStockMovement` (`MovementType` varchar(30), `Quantity`, `UnitCost?`, `ReferenceType`, `ReferenceId` with `UX_SupplierStockMovement_Idempotency`), `PurchaseOrder` (`PurchaseOrderNumber` globally unique, `Status` default `'Draft'`), `PurchaseOrderLine` (`QuantityOrdered`, `QuantityReceived`, `UnitCost`), `PurchaseOrderProposalOutcome`.
  - *Customers & Sales:* `Customer` (`Name`, `Phone`, `Email`, `IsActive`), `SalesOrder` (`SalesOrderNumber` globally unique, `Status` default `'Draft'`), `SalesOrderLine` (`QuantityOrdered`, `QuantityFulfilled`, `UnitPrice`).

### B.2 Current End-to-End Workflows

1. **Supplier & External Resource Workflow:**
   - Admins manage `Supplier` (`SuppliersController` / `SupplierService`), category/brand capability matrices (`SupplierCapabilitiesController` / `SupplierCapabilityService`), and `SupplierProduct` catalog links (`SupplierProductsController` / `SupplierProductService`).
   - Admins record supplier stock via `POST /api/suppliers/{supplierId}/stock/replenish` (`SupplierStockController` -> `SupplierStockService.RecordReplenishmentAsync`), which validates category/brand capability, **auto-creates or reactivates `SupplierProduct`**, **overwrites `SupplierProduct.LastPurchasePrice` with `request.UnitCost`**, and inserts `SupplierStockMovementType.ExternalReplenishment`.
   - `OnHand`, `Reserved`, and `AvailableToPromiseQuantity` (ATP) are computed by summing `SupplierStockMovements` in **three separate places**: `SupplierStockService` (lines 218–298), `SupplierCapabilityService.GetEligibleSuppliersForProductAsync` (lines 246–306), and `AnalyticsService.GetSupplierAnalyticsAsync` (lines 584–608).
   - **Frontend (`inventory-frontend/`):** `SupplierDetailPage.jsx` exposes a **"Supplier Stock & Ledger"** tab (`stockSummary`, **"Record Replenishment"** modal capturing `Unit Cost ($)`, and **"Audit Log"** modal). `StockMovementsPage.jsx` displays `Supplier ATP: {s.availableToPromise}` when recording a direct Purchase. `supplierService.js` exposes `/suppliers/{id}/stock/*` endpoints.

2. **Purchasing Workflow (`PurchaseOrdersController`, `PurchaseOrderLinesController`, `PurchaseOrderService`, `ReplenishmentService`, `PurchaseOrderProposalService`):**
   - `CreateAsync`: Validates `Supervisor+` access on `WarehouseId`, active `Supplier`/`Warehouse`/`Product`, capability matrix (`ValidateProductEligibilityAsync`), and warehouse category restriction. **Does not require `SupplierProduct`** and **does not touch `StockMovement` or `SupplierStockMovement`**.
   - `SubmitAsync` (`Draft -> Ordered`): Opens a DB transaction, acquires `SemaphoreSlim` + `SELECT 1 FROM SupplierProduct WITH (UPDLOCK, ROWLOCK)` (which acquires **no DB lock** if no `SupplierProduct` row exists!), checks `line.QuantityOrdered <= ATP`, hard-blocks if insufficient, and writes `SupplierStockMovementType.OrderReserved`.
   - `ReceiveGoodsAsync` (`Ordered / PartiallyReceived -> PartiallyReceived / Received`): Checks `QuantityToReceive <= QuantityOrdered - QuantityReceived` per item, opens a DB transaction (**without** `UPDLOCK`/`sp_getapplock` on `PurchaseOrderLine`), increments `QuantityReceived`, appends `StockMovement` (`Purchase`), and calls `SupplierStockService.FulfillStockForReceiptAsync` (`OrderFulfilledToWarehouse`).
   - `CancelAsync` (`Draft / Ordered -> Cancelled`): Blocked once `PartiallyReceived`. If `Ordered`, writes `SupplierStockMovementType.OrderReleased`.
   - `ReplenishmentService.GetSuggestionsAsync` & `ConvertSuggestionToPoAsync`: Computes `effectiveStock = currentStock + onOrderStock - reservedStock` and creates `Draft` POs. Note: `ConvertSuggestionToPoAsync` defaults `unitPrice` to `0m` when `request.SupplierId` is explicitly provided without `UnitPrice`.
   - `PurchaseOrderProposalPlanner` / `PurchaseOrderProposalService` (AI Assistant): Generates stateless DataProtection-signed draft PO proposals (15-min TTL) using `sp_getapplock` on approval; includes `SupplierAvailability` ATP in the proposal snapshot (causing `409 Conflict` stale checks if supplier ATP shifts).

3. **Customer & Sales Workflow (`CustomersController`, `SalesOrdersController`, `SalesOrderLinesController`, `SalesOrderService`):**
   - `Customer` is an organization-owned external counterparty record (`Name`, `Phone`, `Email`, `IsActive`).
   - `SalesOrder` lifecycle: `Draft -> Confirmed -> PartiallyFulfilled / Fulfilled` (or `Cancelled`).
   - Creating or confirming a `SalesOrder` **does not** immediately deduct physical stock (`ConfirmAsync` only checks `SalesOrderLines.Count > 0`).
   - `FulfillGoodsAsync` opens a DB transaction, acquires `sp_getapplock` (`StockLock_{warehouseId}_{productId}`) in deterministic `ProductId` order, validates `GetCurrentStockAsync >= neededQty`, increments `QuantityFulfilled`, and writes `StockMovementType.Sale` (`ReferenceType = "SalesOrder"`, `ReferenceId = "{SalesOrderNumber}#L{LineNumber}"`).
   - Direct `Sale` movements in `StockMovementService` (when `ReferenceType == "Customer"`) automatically synthesize a `Fulfilled` `SalesOrder` + `SalesOrderLine` (`DirectSaleOrderSyncTests.cs`).

4. **Inventory Ledger Workflow (`StockMovementsController`, `StockMovementService`, `StockCountService`):**
   - Append-only `StockMovement` ledger; warehouse stock is derived from `SUM(Inbound - Outbound)` under `sp_getapplock` (`StockLock_{warehouseId}_{productId}`) so concurrent sales/transfers/adjustments cannot produce negative stock.
   - `TransferStockAsync` locks both source and destination `(WarehouseId, ProductId)` pairs in deterministic order and creates linked `TransferOut` + `TransferIn` rows.
   - `StockCountService` posts `AdjustmentIn` / `AdjustmentOut` upon count session approval.
   - Direct `Purchase` in `StockMovementService`: if `SupplierId` is present, validates `SupplierProduct` + checks `SupplierStockService` ATP (without lock) and writes `OrderFulfilledToWarehouse` (`"DIRECT-RECEIPT"`). If `SupplierId` is omitted, bypasses all supplier checks. **Never creates a `PurchaseOrder` and never records `UnitCost`.**

### B.3 Classification of Findings

| Category | Finding & Evidence |
|---|---|
| **Confirmed Implementation Problems** | 1. **Supplier Stock Domain Flaw:** `SupplierStockMovement` (`SupplierStockService.cs`, `SupplierStockController.cs`) models external vendor stock as controllable inventory and blocks `PurchaseOrderService.SubmitAsync` & `StockMovementService` direct purchases.<br>2. **Pricing Overwrite & Sales Leak:** `SupplierStockService.RecordReplenishmentAsync` (`lines 104-107`) overwrites `SupplierProduct.LastPurchasePrice` with `ExternalReplenishment.UnitCost`; `SalesOrderService.ResolveDefaultUnitPriceAsync` (`lines 879-885`) & `StockMovementService.ResolveSaleUnitPriceAsync` (`lines 396-402`) fall back to `SupplierProducts.LastPurchasePrice` as a customer selling price.<br>3. **Draft PO Update Validation Bypass:** `PurchaseOrderService.UpdateAsync` (`lines 468-505`) replaces lines without calling `ValidateProductEligibilityAsync` or `ValidateCategoryEligibilityAsync`.<br>4. **Over-Receiving & Concurrency Bugs in `ReceiveGoodsAsync`:** `PurchaseOrderService.ReceiveGoodsAsync` (`lines 689-794`) allows duplicate `PurchaseOrderLineId` entries in one request to exceed `QuantityOrdered`, uses substring `.Contains("#DOC#")` without a unique DB index for duplicate receipts, and lacks `sp_getapplock`/`RowVersion` locking.<br>5. **`AnalyticsService` Reserved Bug:** `AnalyticsService.GetSupplierAnalyticsAsync` (`lines 602-605`) omits the `!ReferenceId.Contains("DIRECT-RECEIPT")` filter used by `SupplierStockService`, corrupting supplier `Reserved` metrics.<br>6. **Azure Seed Data Bugs (`scripts/seed_azure_demo_data.sql`):** Inserts invalid `SupplierStockMovement.MovementType = 'InitialStock'` (lines 268-271) and negative `StockMovement.Quantity` on `'Sale'` rows (lines 357-373).<br>7. **Supplier Ledger Route Bug:** `SupplierStockController.GetProductMovements` (`products/{productId:guid}/movements`) binds `[FromQuery] Guid? productId`, ignoring the route parameter. |
| **Potential Design Problems (Investigate)** | 1. **Direct `Purchase` vs `PurchaseOrder` Split:** `StockMovementService` allows direct `Purchase` movements without a `PurchaseOrder` or `UnitCost`, leaving `AverageInventoryCost` (`AnalyticsService` lines 348-384) blind to direct purchases and warehouse transfers.<br>2. **Hard-Deleting `SupplierProduct`:** `SupplierProductService.DeleteAsync` hard-deletes rows even if referenced historically in POs.<br>3. **`Product.ReorderThreshold` vs `WarehouseProductSetting.ReorderPoint`:** Duplicate threshold concepts exist at global `Product` level vs per-warehouse `WarehouseProductSetting`.<br>4. **Partially Received PO Cancellation:** `PurchaseOrderService.CancelAsync` blocks cancelling remaining unreceived quantities on `PartiallyReceived` orders. |
| **Already-Correct Functionality (Preserve)** | 1. **Append-Only `StockMovement` Ledger + `sp_getapplock`:** Atomic concurrency-safe balance derivation (`StockMovementService.cs`, `StockConcurrencyIntegrationTests.cs`, `StockTransferTransactionIntegrationTests.cs`).<br>2. **`SalesOrder` Lifecycle & `DirectSaleOrderSync`:** Stock validated under lock at dispatch (`FulfillGoodsAsync`), not prematurely deducted on `Draft`/`Confirm`.<br>3. **`WarehouseAssignment` RBAC & `OrderWarehouseScope`:** Clean separation of global `Admin` vs per-warehouse `Employee`/`Supervisor`/`Manager`.<br>4. **`StockCountSession` Reconciliation & `AuditLog`:** Structured cycle counting and operational audit trail.<br>5. **Stateless Signed AI Proposals (`PurchaseOrderProposalService`):** Read-only planning with `IDataProtector` + `sp_getapplock` idempotency. |
| **Recommended Architectural Improvements** | 1. Decommission `SupplierStockMovement` / external ATP blocking; retain `SupplierProduct` purely for commercial sourcing terms.<br>2. Introduce `GoodsReceipt` & `GoodsReceiptLine` with idempotency key and `sp_getapplock` on PO receipt.<br>3. Record `UnitCost` on `StockMovement` (or derive valuation from `GoodsReceiptLine` + `PurchaseOrderLine` + transfer cost propagation).<br>4. Establish an EF Core migrations baseline for `InventoryDbContext` so schema changes remain versioned and clean. |

---

## C. Target Business Model

> **Architecture Scope (Option A):** Stockly operates as a **single-company, multi-warehouse** system. The subscribing company is the implicit single owner of the instance; no `Organization` or `Tenant` entity is introduced.

| Entity | Ownership & Responsibility | Key Relationships |
|---|---|---|
| **`Warehouse`** | Physical storage facility owned and operated by the company. Holds company inventory. | Has many `WarehouseAssignment`s, `WarehouseCategoryRestriction`s, `WarehouseProductSetting`s, `StockMovement`s. |
| **`Product`** | Catalog item managed, purchased, stored, and sold by the company. Catalog membership ≠ owned stock. | Belongs to `Category`, `UnitOfMeasure`, optional `Brand`. Unique `SKU`. |
| **`Category` / `Brand`** | Company-wide product classification and brand master data. | Unique `Name`. |
| **`Supplier`** | External vendor entity from which the company purchases goods. **Has no inventory account in Stockly.** | Optionally constrained by `SupplierCategoryCapability` / `SupplierBrandCapability`. |
| **`SupplierProduct`** *(Retained, Clarified)* | **Commercial offering/contract record only** (NOT supplier inventory). Stores vendor SKU (`SupplierProductCode`), agreed/last purchase price (`LastPurchasePrice`), `LeadTimeDays`, and `IsPreferred`. | Links `Supplier` and `Product`. Unique `(SupplierId, ProductId)`. |
| **`Customer`** | External counterparty purchasing goods from the company. | Has many `SalesOrder`s. |
| **`PurchaseOrder` & `PurchaseOrderLine`** | Commercial procurement commitment between the company and a `Supplier` for delivery to a `Warehouse`. Captures `UnitCost` and product snapshot (`ProductNameSnapshot`, `ProductSkuSnapshot`) at transaction time. **Does not increase stock.** | Links `Supplier` and `Warehouse`. Statuses: `Draft`, `Ordered`, `PartiallyReceived`, `Received`, `Cancelled` (with optional `ClosedShort` or `Cancelled` remaining lines). |
| **`GoodsReceipt` & `GoodsReceiptLine`** *(New — Justified)* | First-class physical receiving document linked to a `PurchaseOrder` (replacing ad-hoc `#DOC#` strings in `StockMovement.ReferenceId`). Enables **header-level idempotency** (`ReceiptReferenceNumber` unique per PO), receipt history, supplier invoice reference, and atomic linkage to `StockMovement`. | `GoodsReceipt` links `PurchaseOrder` and `Warehouse`. `GoodsReceiptLine` links `GoodsReceipt`, `PurchaseOrderLine`, `Product`, `QuantityReceived`, `UnitCost`, and `StockMovementId`. |
| **`SalesOrder` & `SalesOrderLine`** | Commercial sales commitment with a `Customer` fulfilled from a `Warehouse`. Deducts stock **only on dispatch** (`FulfillGoodsAsync`). | Links `Customer` and `Warehouse`. Statuses: `Draft`, `Confirmed`, `PartiallyFulfilled`, `Fulfilled`, `Cancelled`. |
| **`StockMovement`** | Single append-only ledger of the company's physical inventory movements (`Purchase`, `Sale`, `TransferIn`, `TransferOut`, `AdjustmentIn`, `AdjustmentOut`, and future `CustomerReturn` / `SupplierReturn`). Optional `UnitCost` for acquisition/valuation traceability. | Links `Warehouse`, `Product`, optional `AdjustmentReason`, optional `LinkedMovementId`. |

> **Why `GoodsReceipt` + `GoodsReceiptLine` are justified (and `ExternalResource` is not):**
> Currently, `PurchaseOrderService.ReceiveGoodsAsync` fakes a receipt document by embedding `#DOC#{docRef}` into `StockMovement.ReferenceId` and loses `ReceivePurchaseOrderLineItem.Notes`. Introducing `GoodsReceipt` & `GoodsReceiptLine` gives real receipt auditability, DB-enforced duplicate receipt prevention, and clean cost/quantity traceability without adding a second stock ledger. Conversely, `SupplierStockMovement` ("external resource") is removed because Stockly does not own or observe external vendor warehouses.

---

## D. Target Architecture & Domain Relationships

### D.1 Ownership Boundaries & Inventory Ownership Rules
1. **Strict Inventory Ownership:** Only `Warehouse`s belonging to the company hold inventory, derived exclusively from `StockMovement`. `Supplier`s never hold stock balances inside Stockly.
2. **Warehouse Access Boundary:** Company-wide master data (`Product`, `Category`, `Brand`, `Supplier`, `Customer`, `SupplierProduct`) is readable across the company and writable by `Admin`, while operational warehouse workflows (`StockMovement`, `PurchaseOrder`, `SalesOrder`, `StockCountSession`) remain scoped by `WarehouseAssignment` (`Employee` / `Supervisor` / `Manager`) and `OrderWarehouseScope`.
3. **Commercial vs. Inventory Separation:** `SupplierProduct.LastPurchasePrice` is commercial reference data; actual acquisition cost is frozen on `PurchaseOrderLine.UnitCost` / `GoodsReceiptLine.UnitCost` and `StockMovement.UnitCost`. Customer `SalesOrderLine.UnitPrice` never falls back to supplier purchase cost.

### D.2 Target Domain ER Diagram

```mermaid
erDiagram
    Category ||--o{ Product : classifies
    Brand ||--o{ Product : brands
    UnitOfMeasure ||--o{ Product : measures

    Supplier ||--o{ SupplierProduct : offers
    Product ||--o{ SupplierProduct : "supplied via"

    Supplier ||--o{ PurchaseOrder : fulfills
    Warehouse ||--o{ PurchaseOrder : receives
    PurchaseOrder ||--|{ PurchaseOrderLine : contains
    Product ||--o{ PurchaseOrderLine : "ordered on"

    PurchaseOrder ||--o{ GoodsReceipt : "received via"
    Warehouse ||--o{ GoodsReceipt : "stores at"
    GoodsReceipt ||--|{ GoodsReceiptLine : records
    PurchaseOrderLine ||--o{ GoodsReceiptLine : "satisfied by"
    GoodsReceiptLine ||--|| StockMovement : "posts"

    Customer ||--o{ SalesOrder : places
    Warehouse ||--o{ SalesOrder : dispatches
    SalesOrder ||--|{ SalesOrderLine : contains
    Product ||--o{ SalesOrderLine : "sold on"

    Warehouse ||--o{ StockMovement : "ledger for"
    Product ||--o{ StockMovement : "tracks qty"
```

### D.3 Core Operational Flows

#### 1. Purchase & Goods Receipt Flow
```mermaid
flowchart LR
    A[Select Supplier & Warehouse] --> B[Create Draft PO<br/>Freeze UnitCost & Product Snapshot]
    B --> C[Submit PO: Draft -> Ordered<br/>No Stock Change, No Supplier ATP Check]
    C --> D[Physical Goods Arrive]
    D --> E[Record GoodsReceipt<br/>Acquire sp_getapplock on PO & Line]
    E --> F{Valid Qty <= Remaining<br/>& Unique ReceiptRef?}
    F -- No --> G[Reject 400/409 & Rollback]
    F -- Yes --> H[Insert GoodsReceipt + Lines<br/>Increment PO Line QuantityReceived<br/>Append StockMovement Purchase + UnitCost]
    H --> I[Update PO Status:<br/>PartiallyReceived or Received]
```

#### 2. Sales & Goods Dispatch Flow
```mermaid
flowchart LR
    A[Select Customer & Warehouse] --> B[Create Draft SalesOrder<br/>Price from Warehouse/Product, Never SupplierCost]
    B --> C[Confirm Order: Draft -> Confirmed<br/>No Physical Deduction Yet]
    C --> D[Dispatch Goods: FulfillGoodsAsync]
    D --> E[Acquire sp_getapplock per Warehouse+Product<br/>Validate StockMovement Balance >= Qty]
    E -- Insufficient --> F[Rollback & Return 400 InsufficientStock]
    E -- Sufficient --> G[Increment QuantityFulfilled<br/>Append StockMovement Sale<br/>Update Status: PartiallyFulfilled / Fulfilled]
```

#### 3. Warehouse Transfer Flow
```mermaid
flowchart LR
    A[Authorize Supervisor on Source<br/>& Access on Destination] --> B[Validate Category Allowed in Dest Warehouse]
    B --> C[Begin Transaction & Acquire sp_getapplock<br/>Deterministic Order on Source & Dest]
    C --> D{Source Stock >= Qty?}
    D -- No --> E[Rollback & Return 400]
    D -- Yes --> F[Append StockMovement TransferOut<br/>Append Linked StockMovement TransferIn]
    F --> G[Commit Transaction & AuditLog]
```

---

## E. Current vs Target Comparison

| Area | Current Behavior | Identified Problem | Proposed Target Behavior | Required Changes |
|---|---|---|---|---|
| **Supplier Stock (`SupplierStockMovement`)** | Admin records `ExternalReplenishment` stock & `UnitCost`; PO `SubmitAsync` & direct `Purchase` block on virtual ATP. | Treats external supplier inventory as company-controlled; conflates supplier batch cost with offer price. | Remove supplier stock tracking & ATP gating from procurement and stock movements. | Decommission `SupplierStockController`, `SupplierStockService`, `SupplierStockMovement`; update `PurchaseOrderService`, `StockMovementService`, `AnalyticsService`, `ProductService`, `Planner`, & frontend UI. |
| **Supplier Pricing (`SupplierProduct`)** | `RecordReplenishmentAsync` mutates `LastPurchasePrice`; `SalesOrderService` & `StockMovementService` fall back to `LastPurchasePrice` for sales price. | External stock entry mutates catalog offer price; supplier cost leaks into customer selling price. | `SupplierProduct` is strictly commercial terms (`LastPurchasePrice`, `LeadTimeDays`, `IsPreferred`). Sales pricing never reads `SupplierProduct`. | Remove replenishment mutation; remove `SupplierProducts` fallback from `SalesOrderService.ResolveDefaultUnitPriceAsync` & `StockMovementService.ResolveSaleUnitPriceAsync`. |
| **PO Creation & Editing** | `UpdateAsync` skips capability & warehouse category checks; `CreateAsync` doesn't snapshot product text; `ConvertSuggestionToPoAsync` defaults price to `0`. | Invalid products/categories can be injected on Draft update; historical PO lines lose name/SKU if catalog changes. | Enforce capability & warehouse restriction checks on both `CreateAsync` and `UpdateAsync`; snapshot product SKU/name on `PurchaseOrderLine`; resolve catalog price on replenishment convert. | Update `PurchaseOrderService.UpdateAsync`, `PurchaseOrderLine` entity, `ReplenishmentService.ConvertSuggestionToPoAsync`. |
| **PO Receiving & `GoodsReceipt`** | `ReceiveGoodsAsync` has no `GoodsReceipt` entity, no `sp_getapplock`, substring duplicate check, and allows duplicate `LineId` over-receiving. | Concurrent or malformed receive requests can corrupt `QuantityReceived` and double-credit warehouse stock. | Introduce `GoodsReceipt` & `GoodsReceiptLine` with DB unique receipt reference, deterministic `sp_getapplock`, and aggregated per-line validation. | Add `GoodsReceipt`/`GoodsReceiptLine`, refactor `PurchaseOrderService.ReceiveGoodsAsync`, add `GET .../receipts` endpoint & UI receipt history. |
| **Inventory Valuation (`UnitCost`)** | `StockMovement` has no `UnitCost`; direct `Purchase` & `TransferIn` have zero cost visibility. | `AverageInventoryCost` ignores direct purchases and transfers. | Store nullable `UnitCost` on `StockMovement` for inbound costed movements (`Purchase`, `TransferIn`). | Add `UnitCost` column to `StockMovement`, populate from `GoodsReceiptLine` / optional direct purchase cost / source avg cost on transfer. |
| **Tenancy & Access Model** | Single-company DB with global `Admin` + per-warehouse `WarehouseAssignment` RBAC. | Fits single-company operations well; multi-tenancy is out of scope. | Preserve single-company, multi-warehouse architecture (Option A). | Keep clean service/context boundaries without adding `Organization`/`Tenant` entities or tenant query filters. |

---

## F. Detailed Implementation Phases

### Phase 1: Fix Immediate Data & Domain Integrity Bugs (Low-Risk Quick Wins)
- **Objective:** Eliminate active bugs in PO validation, receiving safety, sales pricing fallback, analytics reserved calculation, and seed scripts without breaking existing contracts.
- **Exact Files/Classes:**
  - `InventoryManagementSystem.Business/PurchaseOrders/Services/PurchaseOrderService.cs` (`UpdateAsync`, `ReceiveGoodsAsync`)
  - `InventoryManagementSystem.Business/SalesOrders/Services/SalesOrderService.cs` (`ResolveDefaultUnitPriceAsync`)
  - `InventoryManagementSystem.Business/StockMovements/Services/StockMovementService.cs` (`ResolveSaleUnitPriceAsync`)
  - `InventoryManagementSystem.Business/Replenishment/Services/ReplenishmentService.cs` (`ConvertSuggestionToPoAsync`)
  - `InventoryManagementSystem.Business/Analytics/Services/AnalyticsService.cs` (`GetSupplierAnalyticsAsync`)
  - `scripts/seed_azure_demo_data.sql`
- **Backend & Validation Rules:**
  1. In `PurchaseOrderService.UpdateAsync`: run `_capabilityService.ValidateProductEligibilityAsync` and `_warehouseRestrictionService.ValidateCategoryEligibilityAsync` for every replacement line.
  2. In `PurchaseOrderService.ReceiveGoodsAsync`: aggregate `request.Items` by `PurchaseOrderLineId` before validating `QuantityToReceive <= remainingAllowed`; acquire `sp_getapplock` on `PurchaseOrder_{po.Id:N}` inside the transaction and re-load `PurchaseOrderLines` before mutating `QuantityReceived`.
  3. Remove `SupplierProducts.LastPurchasePrice` fallback from `SalesOrderService.ResolveDefaultUnitPriceAsync` and `StockMovementService.ResolveSaleUnitPriceAsync`.
  4. In `ReplenishmentService.ConvertSuggestionToPoAsync`: look up `SupplierProduct.LastPurchasePrice` even when `request.SupplierId` is explicitly supplied and `UnitPrice` is null.
  5. Fix `scripts/seed_azure_demo_data.sql`: use positive `Quantity` on `'Sale'` `StockMovement` rows and valid `SupplierStockMovementType` (`'ExternalReplenishment'`) temporarily until Phase 2 removes supplier stock.
- **Database / Frontend / API Changes:** None.
- **Tests Required:** Add unit/integration tests in `OrderWorkflowIntegrationTests.cs` for Draft `UpdateAsync` capability rejection, duplicate `PurchaseOrderLineId` over-receiving rejection, and concurrent `ReceiveGoodsAsync` locking; verify `SalesOrderLifecycleTests.cs` pricing fallback.
- **Acceptance Criteria:** All existing tests pass; concurrent PO receipts cannot over-receive; Draft PO update cannot bypass warehouse/supplier restrictions.
- **Dependencies:** None.

### Phase 2: Decouple & Decommission External Supplier Stock (`SupplierStockMovement`)
- **Objective:** Remove the incorrect assumption that Stockly tracks or reserves external supplier inventory, while preserving `Supplier`, capabilities, and `SupplierProduct` commercial terms.
- **Exact Files/Classes:**
  - *Backend:* `PurchaseOrderService.cs` (`SubmitAsync`, `ReceiveGoodsAsync`, `CancelAsync`), `StockMovementService.cs` (`RecordMovementAsync`), `SupplierCapabilityService.cs` (`GetEligibleSuppliersForProductAsync`), `AnalyticsService.cs` (`GetSupplierAnalyticsAsync`), `ProductService.cs` (`BuildDeleteReportAsync`), `PurchaseOrderProposalPlanner.cs`, `SupplierStockController.cs`, `SupplierStockService.cs`, `ProductsController.cs`, `Program.cs`.
  - *Frontend:* `inventory-frontend/src/services/supplierService.js`, `inventory-frontend/src/pages/SupplierDetailPage.jsx`, `inventory-frontend/src/pages/StockMovementsPage.jsx`.
  - *Tests:* `SupplierStockConcurrencyIntegrationTests.cs`, `SupplierWarehouseCapabilityIntegrationTests.cs`, `OrderWorkflowIntegrationTests.cs`, `WarehouseAuthorizationIntegrationTests.cs`, `CompanyWideAuthorizationIntegrationTests.cs`, `AgentProposalSqlTests.cs`, `DirectSaleOrderSyncTests.cs`, `StockConcurrencyIntegrationTests.cs`, `StockTransferTransactionIntegrationTests.cs`.
- **Backend & API Contract Changes:**
  - `PurchaseOrderService.SubmitAsync`: transition `Draft -> Ordered` without calling `ReserveStockForPurchaseOrderAsync` (re-validate active supplier, warehouse, products, and capabilities).
  - `PurchaseOrderService.ReceiveGoodsAsync` & `CancelAsync`: remove `FulfillStockForReceiptAsync` and `ReleaseReservationForPurchaseOrderAsync`.
  - `StockMovementService.RecordMovementAsync`: for direct `Purchase`, keep optional `Supplier` + capability + `SupplierProduct` validation if `SupplierId` is provided, **remove** ATP blocking (`InsufficientSupplierStock`) and `FulfillStockForReceiptAsync`.
  - Deprecate/remove `SupplierStockController` (`api/suppliers/{supplierId}/stock/*`) and `SupplierStockService`; strip `OnHandQuantity`, `ReservedQuantity`, `AvailableToPromiseQuantity` from `EligibleSupplierDto` and `SupplierAvailability` from `ProposalLine` (or mark deprecated/null in a transitional release).
- **Frontend Changes:**
  - Remove the **"Supplier Stock & Ledger"** tab, **"Record Replenishment"** modal, and supplier stock API calls from `SupplierDetailPage.jsx` & `supplierService.js` (keeping Overview, Catalog/`SupplierProduct`, and Capabilities tabs).
  - Remove `Supplier ATP` display/blocking from `StockMovementsPage.jsx`.
- **Database Changes:** Keep `SupplierStockMovement` table read-only/archived in this phase (drop in Phase 4/Migration step after verification).
- **Acceptance Criteria:** POs can be submitted and received without seeding `SupplierStockMovement`; no UI or API exposes virtual supplier stock balances.
- **Dependencies:** Phase 1.

### Phase 3: Introduce `GoodsReceipt` & `GoodsReceiptLine` + PO Snapshots & Ledger `UnitCost`
- **Objective:** Replace `#DOC#` string encoding with a proper `GoodsReceipt` document, add DB-enforced receipt idempotency, snapshot product identity on PO lines, and record `UnitCost` on `StockMovement`.
- **Exact Files/Classes:**
  - *DataAccess:* New `Entities/GoodsReceipt.cs`, `Entities/GoodsReceiptLine.cs`; updates to `Entities/PurchaseOrder.cs`, `Entities/PurchaseOrderLine.cs`, `Entities/StockMovement.cs`, `Persistence/InventoryDbContext.cs`.
  - *Business:* `PurchaseOrderService.cs` (`ReceiveGoodsAsync`, `GetReceiptsAsync`), `PurchaseOrderLine.cs` DTOs, `StockMovementService.cs`, `AnalyticsService.cs` (`GetWarehouseInventoryAsync` valuation).
  - *API & Frontend:* `PurchaseOrdersController.cs` (`GET /api/purchase-orders/{id}/receipts`), `PurchaseOrdersPage.jsx` (Receipt History section & optional invoice/receipt reference input in Receive modal).
- **Validation & Business Rules:**
  - `GoodsReceipt.ReceiptReferenceNumber` (optional or user-supplied) enforced unique per `PurchaseOrderId` (`UX_GoodsReceipt_PO_Reference` filtered where not null).
  - Every `GoodsReceiptLine` creates a linked `StockMovement` (`Type = Purchase`, `ReferenceType = "GoodsReceipt"`, `ReferenceId = goodsReceipt.ReceiptNumber`, `UnitCost = poLine.UnitCost`) inside one transaction under `sp_getapplock`.
  - `PurchaseOrderLine` stores `ProductNameSnapshot` and `ProductSkuSnapshot` at creation/line-add time.
  - Optional: allow cancelling remaining unreceived quantities on `PartiallyReceived` POs via an explicit `"Close Short / Cancel Remaining"` action if required by business ops.
- **Tests Required:** Partial receipt, duplicate `ReceiptReferenceNumber` -> `409 Conflict`, transactional rollback if `StockMovement` fails, `AverageInventoryCost` verification with `StockMovement.UnitCost`.
- **Acceptance Criteria:** Full receipt audit trail queryable per PO; zero `#DOC#` string parsing; `UnitCost` preserved on both `PurchaseOrderLine` and `StockMovement`.
- **Dependencies:** Phase 2.

### Phase 4: Introduce EF Core Migrations Baseline for `InventoryDbContext`
- **Objective:** Bring `InventoryDbContext` under formal EF Core migration management (matching `ApplicationIdentityDbContext`) so schema changes from Phase 3 and future releases are versioned and reversible.
- **Exact Files/Classes:** `InventoryManagementSystem.DataAccess/Persistence/Migrations/` (new), `InventoryManagementSystem/DeploymentPreparationTests.cs`, `Database/init_azure_sql_schema.sql`.
- **Migration Ordering:** Generate baseline migration matching existing production schema, then incremental migrations for `GoodsReceipt`/`GoodsReceiptLine`, `PurchaseOrderLine` snapshots, `StockMovement.UnitCost`, and dropping `SupplierStockMovement` (after archival).
- **Acceptance Criteria:** `dotnet ef database update` initializes an empty DB cleanly and upgrades an existing seeded DB without data loss.
- **Dependencies:** Phase 3.

> **Out of Scope (Option A Confirmed):** Multi-tenancy (`Organization`/`Tenant` entities, `OrganizationId`/`TenantId` columns, EF Core tenant query filters, and tenant-scoped authentication) is removed from the current roadmap. Standard Clean Architecture service boundaries and `WarehouseAssignment` RBAC are preserved so future SaaS/multi-tenant expansion remains possible if ever needed, without adding speculative abstractions now.

---

## G. Database Migration Strategy

Because Stockly is already deployed on Azure SQL with seeded data (`scripts/seed_azure_demo_data.sql`, `seed_demo_data.sql`), migrations must be **non-destructive and ordered**:

1. **Pre-Migration Data Cleanup (Immediate):**
   - Fix `scripts/seed_azure_demo_data.sql` (`MovementType = 'InitialStock'` -> remove or replace; negative `Sale` quantities -> positive).
   - Run a one-time SQL data-fix on any existing DB seeded by `seed_azure_demo_data.sql` to flip negative `'Sale'` `StockMovement.Quantity` values to `ABS(Quantity)` and remove invalid `'InitialStock'` rows.
2. **Tables & Columns Affected:**
   - **New Tables:** `GoodsReceipt`, `GoodsReceiptLine`, and (optionally) `SupplierStockMovementArchive` if historical `ExternalReplenishment` rows are retained for audit.
   - **Altered Tables:**
     - `PurchaseOrderLine`: add `ProductNameSnapshot nvarchar(200) NULL` -> backfill from `Product.Name` -> set `NOT NULL`; add `ProductSkuSnapshot varchar(50) NULL` -> backfill from `Product.SKU` -> set `NOT NULL`.
     - `StockMovement`: add `UnitCost decimal(18,2) NULL`; backfill `'Purchase'` rows linked to `PurchaseOrder` from `PurchaseOrderLine.UnitCost` where unambiguous.
   - **Foreign Keys & Unique Indexes:**
     - Add `GoodsReceipt` -> `PurchaseOrder` / `Warehouse` FKs and `GoodsReceiptLine` -> `GoodsReceipt` / `PurchaseOrderLine` / `Product` / `StockMovement` FKs.
     - Add filtered unique index `UX_GoodsReceipt_PO_Reference` on `(PurchaseOrderId, ReceiptReferenceNumber) WHERE ReceiptReferenceNumber IS NOT NULL`.
     - Existing single-company unique indexes (`UQ_Product_SKU`, `UQ_Warehouse_Code`, `UQ_Category_Name`, etc.) remain unchanged.
   - **Historical Record Preservation:**
     - **Option A (Recommended):** Backfill `GoodsReceipt` / `GoodsReceiptLine` from existing `StockMovement` rows where `ReferenceType = 'PurchaseOrder'` and `QuantityReceived > 0`, preserving historical receipt dates and costs.
     - **Supplier Stock Data:** Preserve `SupplierProduct` rows (`LastPurchasePrice`, `LeadTimeDays`); only archive/drop `SupplierStockMovement` after confirming no reporting query needs historical `ExternalReplenishment` batches. Do **not** migrate `ExternalReplenishment` into `PurchaseOrder` (they were not real POs with warehouse receipts).
3. **Migration Ordering:**
   1. Baseline `InventoryDbContext` EF Core migration matching current schema (mark applied on existing DBs via `__EFMigrationsHistory`).
   2. Add `GoodsReceipt`, `GoodsReceiptLine`, `PurchaseOrderLine` snapshot columns, `StockMovement.UnitCost` + data backfill.
   3. Deploy Phase 2/3 backend + frontend; verify zero writes to `SupplierStockMovement`.
   4. Archive/drop `SupplierStockMovement`.
4. **Rollback Considerations:** Every schema step uses additive columns/tables first; `SupplierStockMovement` is kept read-only before dropping in a separate step, allowing safe code rollback during Phases 2–3 without data loss.

---

## H. Testing Strategy

1. **Domain & Business Rule Tests:**
   - `PurchaseOrder` state transitions (`Draft -> Ordered -> PartiallyReceived -> Received`, cancellation rules), over-receipt rejection (including duplicate line IDs in one payload), and `SupplierProduct` commercial-only validation.
   - `SalesOrder` pricing isolation (must never read `SupplierProduct.LastPurchasePrice`).
2. **Application Use Case Tests:**
   - `PurchaseOrderService.UpdateAsync` capability and warehouse restriction enforcement.
   - `ReplenishmentService.ConvertSuggestionToPoAsync` price resolution and `PurchaseOrderProposalService` without supplier ATP blocking.
3. **Repository & Database Tests:**
   - EF Core migration smoke test (`DeploymentPreparationTests.cs`) verifying clean initialization and `GoodsReceipt` unique constraints on SQL Server.
   - `GoodsReceipt` unique `ReceiptReferenceNumber` constraint and rollback on `StockMovement` failure.
4. **API Integration Tests:**
   - Update existing suites (`OrderWorkflowIntegrationTests.cs`, `SupplierWarehouseCapabilityIntegrationTests.cs`, `DirectSaleOrderSyncTests.cs`, `AgentProposalSqlTests.cs`) to assert POs submit/receive without `SupplierStockMovement`.
   - Deprecate/replace `SupplierStockConcurrencyIntegrationTests.cs` with `GoodsReceiptConcurrencyIntegrationTests.cs` testing concurrent `ReceiveGoodsAsync` under `sp_getapplock`.
5. **Authorization & Warehouse RBAC Tests:**
   - Extend `WarehouseAuthorizationIntegrationTests.cs` and `CompanyWideAuthorizationIntegrationTests.cs` to verify `Admin` vs per-warehouse `Manager`/`Supervisor`/`Employee` boundaries remain intact across new `GoodsReceipt` endpoints.
6. **Inventory Ledger Consistency Tests:**
   - Verify `StockMovement` balances remain non-negative under `StockConcurrencyIntegrationTests.cs` and `StockTransferTransactionIntegrationTests.cs`, and verify `UnitCost` / `AverageInventoryCost` accuracy.
7. **Frontend Workflow & Regression Tests:**
   - Update `inventory-frontend` tests (`routes.smoke.test.js`, `warehousePermissions.test.js`) and add component/API mock verification for `SupplierDetailPage.jsx` (no supplier stock tab), `PurchaseOrdersPage.jsx` (goods receipt history), and `StockMovementsPage.jsx` (no ATP block).

---

## I. Risks & Architectural Decisions

| Decision | Why Recommended | Alternative Considered & Rejected | Unresolved Questions / Assumptions |
|---|---|---|---|
| **Remove `SupplierStockMovement` completely (after archival)** | External vendor stock cannot be reliably owned or tracked by Stockly; keeping it misleads users and blocks valid POs. | *Make supplier ATP "informational only":* Rejected because maintaining an unused `ExternalReplenishment` UI/ledger still invites confusion and dead code. | **Question:** Should existing `ExternalReplenishment` rows in `seed_demo_data.sql` simply be archived/dropped, or did any stakeholder expect them to be exported first? |
| **Add `GoodsReceipt` & `GoodsReceiptLine`** | Provides real receiving audit trail, supplier invoice reference, and DB-enforced duplicate receipt protection. | *Keep `#DOC#` string parsing on `StockMovement.ReferenceId`:* Rejected—brittle substring checks and fails under concurrency. | **Assumption:** One `GoodsReceipt` maps to one `PurchaseOrder` (standard 1:N PO-to-Receipts). Consolidated multi-PO receipts are out of scope. |
| **Single-Company, Multi-Warehouse Architecture (Option A)** | Matches Stockly's actual single-company business model, avoids invasive `OrganizationId` / query-filter / Identity changes across 31 tables, and keeps `WarehouseAssignment` RBAC focused and simple. | *Full shared-DB multi-tenancy (`OrganizationId` + EF query filters):* Rejected for now—adds significant schema, auth, and test complexity for an unconfirmed SaaS requirement. Clean service boundaries keep future expansion possible. | **Assumption:** One company operates this Stockly deployment; all `Admin` users administer that same company's catalog and warehouses. |
| **Keep `Supervisor` & `Manager` Warehouse Policies Distinct in Code** | `Program.cs` already registers `RequireWarehouseManager`, even though controllers currently only check `RequireWarehouseSupervisor`. | *Delete `WarehouseAssignmentRole.Manager`:* Rejected to preserve future approval hierarchy (e.g., Manager-only PO approval or stock count sign-off). | **Question:** Should direct `Purchase` in `StockMovementService` require a `PurchaseOrder` or remain allowed for opening balances with an optional `UnitCost`? |

---

## J. Final Implementation Checklist

- [ ] **Phase 1 — Bug & Data Fixes:** Fix `PurchaseOrderService.UpdateAsync` capability/warehouse checks, `ReceiveGoodsAsync` duplicate-line & `sp_getapplock` concurrency, `SalesOrderService`/`StockMovementService` pricing fallback, `ReplenishmentService` unit price lookup, and `scripts/seed_azure_demo_data.sql` sign/`MovementType` bugs.
- [ ] **Phase 1 Verify:** Run `dotnet test` and confirm all integration tests pass.
- [ ] **Phase 2 — Remove Supplier Stock:** Remove ATP reservation/fulfillment/release hooks from `PurchaseOrderService`, `StockMovementService`, `PurchaseOrderProposalPlanner`, `SupplierCapabilityService`, `AnalyticsService`, and `ProductService`; remove `SupplierStockController` & `SupplierStockService`; remove Supplier Stock UI from `SupplierDetailPage.jsx` & `StockMovementsPage.jsx`.
- [ ] **Phase 2 Verify:** Update/remove `SupplierStockConcurrencyIntegrationTests.cs` & affected tests; run `dotnet test` + `npm run build`.
- [ ] **Phase 3 — `GoodsReceipt` & Costing:** Add `GoodsReceipt` & `GoodsReceiptLine` entities, `PurchaseOrderLine` snapshots, `StockMovement.UnitCost`, receipt idempotency, `GET .../receipts` API, and PO receipt history UI.
- [ ] **Phase 3 Verify:** Add and pass `GoodsReceiptConcurrencyIntegrationTests.cs` + valuation tests.
- [ ] **Phase 4 — EF Core Migrations:** Establish `InventoryDbContext` EF Core migrations baseline, backfill `GoodsReceipt` & `UnitCost`, and archive/drop `SupplierStockMovement`.
- [ ] **Final Verification:** Run full `dotnet test` (including `GoodsReceiptConcurrencyIntegrationTests.cs`, `WarehouseAuthorizationIntegrationTests.cs`, `DeploymentPreparationTests`), and frontend build/smoke tests (`npm run build`, `node --test`).
