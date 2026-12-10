# Stockly — Complete Technical Documentation & Project Overview

> **Scope & Verification Note:** This document is based on a direct inspection of the Stockly (`InventoryManagementSystem`) repository, including its `.NET 8` backend, `React` frontend, `EF Core` migrations, `xUnit` integration/unit tests, `Docker` configuration, `GitHub Actions` workflows, and planning documents. Where reasoning is not explicitly recorded in repository documentation or code comments, it is marked as inferred. No secrets, credentials, or connection strings are included.

---

## 1. Project Overview

### What Stockly Is
**Stockly** (repository name: `InventoryManagementSystem`) is a full-stack, single-company, multi-warehouse inventory, procurement, sales, and demand-forecasting management system. It combines an ASP.NET Core 8 Web API backend, an append-only SQL Server stock ledger, a React 19 single-page application (SPA), and an AI Inventory Assistant powered by OpenRouter.

### Problem It Solves
Small-to-mid-sized product businesses operating multiple warehouses often struggle with:
- **Inaccurate stock balances** caused by mutable `QuantityOnHand` counters that drift under concurrent sales, transfers, or retried HTTP requests.
- **Uncontrolled warehouse operations**, where staff in one facility can accidentally view or mutate stock in another, or receive prohibited product categories.
- **Disconnected procurement and costing**, where purchase orders lack formal receiving documents, unit cost snapshots, or supplier eligibility controls.
- **Reactive replenishment**, where stockouts and dormant inventory go unnoticed until orders fail.

Stockly addresses these issues with an **append-only `StockMovement` ledger**, **SQL Server transaction locks (`sp_getapplock`)**, **idempotent receiving and fulfillment workflows**, **warehouse-scoped role-based access control (RBAC)**, **statistical demand forecasting**, and a **tool-calling AI assistant** that can analyze live warehouse data and prepare draft order proposals for human approval.

### Target Users
- **System Administrators (`Admin`)**: Manage users, global roles, warehouse assignments, master catalog data (products, categories, brands, suppliers, customers), warehouse category restrictions, and company-wide audit/analytics oversight.
- **Warehouse Managers (`Manager`) & Supervisors (`Supervisor`)**: Oversee assigned warehouses, execute stock movements and inter-warehouse transfers, create/submit/receive purchase orders, confirm/fulfill sales orders, review/approve stock count adjustments, configure reorder thresholds, and approve AI-generated order proposals.
- **Warehouse Employees (`Employee`)**: View assigned warehouse inventory, activity summaries, replenishment suggestions, and orders, and create/record physical stock count sessions.

### Main Purpose, Value & Real-World Scenarios Supported
1. **Multi-Warehouse Stock Control**: Track exact physical inventory per product per warehouse, enforce category whitelists per facility, and execute atomic inter-warehouse transfers.
2. **End-to-End Procurement**: Manage suppliers, supplier category/brand capabilities, supplier product catalogs/preferred vendors, draft-to-received Purchase Orders, and partial/full Goods Receipts with cost snapshots.
3. **Sales & Order Fulfillment**: Manage customers, product default selling prices, and Sales Orders from `Draft` through `Confirmed`, `PartiallyFulfilled`, and `Fulfilled`, alongside direct counter/ad-hoc sales and purchases.
4. **Cycle Counting & Reconciliation**: Run full or partial physical stock count sessions, compute discrepancies against system balances, and post supervisor-approved `AdjustmentIn`/`AdjustmentOut` ledger entries.
5. **Replenishment & Forecasting**: Detect items below reorder point, convert replenishment suggestions directly into draft POs, and project 7/30/90-day demand and stockout risk using historical sales movements.
6. **AI-Assisted Operations**: Allow users to ask natural-language questions scoped strictly to their authorized warehouses and generate reviewable PO/SO draft proposals.

---

## 2. Features & Functionalities

### 2.1 Authentication & Authorization
- **JWT Authentication (`POST /api/auth/login`)**: Uses ASP.NET Core Identity (`ApplicationUser`) with `SignInManager.CheckPasswordSignInAsync(..., lockoutOnFailure: true)`. Lockout triggers after `5` failed attempts for `10 minutes`. Passwords require minimum length `8` with uppercase, lowercase, digit, non-alphanumeric, and unique character rules.
- **Two-Tier RBAC Model (Option A — Single Company, Multi-Warehouse)**:
  - **Global Roles**: `Admin` (full company-wide access across all endpoints and warehouses), `WarehouseManager`, `Employee`.
  - **Warehouse-Scoped Roles (`WarehouseAssignment`)**: Assigned per `(UserId, WarehouseId)` with hierarchy `Employee (0) < Supervisor (1) < Manager (2)`. Enforced by `WarehouseRoleHandler` (`RequireWarehouseEmployee`, `RequireWarehouseSupervisor`, `RequireWarehouseManager`) and `OrderWarehouseScope` / `WarehouseAccess`.
  - **Anti-Enumeration & Scope Isolation**: Non-admins querying unauthorized warehouses or orders receive `403` or `404` without leaking cross-warehouse existence; `AuditLogsController` nulls `TransferStock` details for non-admins when the counterpart warehouse is outside their scope.
- **Protected Demo Accounts (`DemoAccountProtection`)**: Shared demo accounts are guarded from password changes, email/username edits, role changes, deactivation, and assignment modifications.

### 2.2 User, Profile & Role Management
- **Admin User Management (`UsersController`, `WarehouseAssignmentsController`)**: Admins can list users (`GET /api/users`), create users with optional initial warehouse assignments (`POST /api/users`), update global roles (`PATCH /api/users/{id}/role`), toggle active status (`PATCH /api/users/{id}/status`), and assign/update/toggle warehouse-specific roles. Self-demotion and self-deactivation are blocked.
- **Self-Service Profile (`ProfileController`, `/profile`)**: Authenticated users can view their profile and warehouse assignments (`GET /api/auth/me`), update display name/email/username (`PUT /api/auth/me`, requiring current password when changing email), and change their password (`POST /api/auth/me/password`).

### 2.3 Products, Categories, Brands & Units of Measure
- **Products (`ProductsController`, `ProductService`)**:
  - Auto-generates unique SKUs (`PRD-{8-char-hex}`).
  - Enforces unique `(Name, CategoryId, BrandId, UnitOfMeasureId)` combinations and validates active `Category`, `UnitOfMeasure`, and optional `Brand`.
  - Supports optional `DefaultSellingPrice` (`> 0` when provided) and `SellingPrice`.
  - **Delete Integrity Check (`GET /api/products/{id}/delete-check`, `DELETE /api/products/{id}`)**: Returns a `DeleteIntegrityReport` distinguishing immutable history blockers (`StockMovement`, non-Draft `PurchaseOrderLine`/`SalesOrderLine`, `StockCountItem`) from removable configuration (`SupplierProduct`, `WarehouseProductSetting`). Products with historical records cannot be hard-deleted and must be deactivated instead (`PATCH /api/products/{id}/status`).
- **Categories & Brands (`CategoriesController`, `BrandsController`)**: Admin-managed master data with unique trimmed names and active/inactive toggling. `GET /api/categories/{id}/brands` returns active brands used by active products in that category.
- **Units of Measure (`UnitOfMeasuresController`)**: Read-only API (`GET /api/unit-of-measures`) returning active or all seeded units (e.g., `PCS`, `BOX`, `CTN`, `KG`, `L`, `M`).

### 2.4 Warehouses & Inventory Management
- **Warehouses (`WarehousesController`, `WarehouseService`)**: Auto-generates unique codes (`WH-{8-char-hex}`), enforces unique `(Name, Address)`, supports active/inactive status toggling, and enforces `DeleteIntegrityReport` checks before deletion.
- **Warehouse Category Restrictions (`WarehouseRestrictionService`)**: Warehouses default to `CanAcceptAllCategories = true`. Admins can restrict a warehouse to a whitelist of `WarehouseCategoryRestriction` records. Inbound `Purchase`, `AdjustmentIn`, and `TransferIn` operations validate against these rules, and `WarehouseRestrictionService` blocks restricting a category if the warehouse currently holds positive physical stock in a disallowed category.
- **Warehouse-Specific Selling Prices**: `GET /api/warehouses/{warehouseId}/selling-prices` and `PUT /api/warehouses/{warehouseId}/selling-prices/{productId}` allow storing per-warehouse `SellingPrice` overrides on `WarehouseProductSetting`.

### 2.5 Suppliers & Purchasing Workflows
- **Suppliers (`SuppliersController`)**: Admin-managed vendor directory validating unique email (`MailAddress`) and phone format (`^07\d{8}$`).
- **Supplier Capabilities (`SupplierCapabilitiesController`)**: Defines what categories (`CanSupplyAllCategories` + `SupplierCategoryCapability`) and brands (`CanSupplyAllBrands` + `SupplierBrandCapability`) a supplier is authorized to supply.
- **Supplier Catalog (`SupplierProductsController`)**: Links `(SupplierId, ProductId)` with `LastPurchasePrice` (`>= 0`), `LeadTimeDays` (`>= 0`), optional `SupplierProductCode` (auto-generates `SUP-{4char}-{SKU}` if omitted), and `IsPreferred` (filtered unique index ensures at most one active preferred supplier per product).

### 2.6 Purchase Orders & Goods Receipts
- **Purchase Order Lifecycle (`PurchaseOrdersController`, `PurchaseOrderLinesController`)**:
  - Statuses: `Draft -> Ordered -> PartiallyReceived -> Received` (or `Cancelled` from `Draft`/`Ordered`).
  - Only `Draft` POs can be edited or deleted. Lines validate active supplier/warehouse/product, supplier capability, warehouse category restrictions, no duplicate products per PO, `QuantityOrdered > 0`, `UnitCost >= 0`, and `ExpectedDeliveryDate.Date >= OrderDate.Date`.
  - **Snapshots**: `PurchaseOrderLine` stores `ProductNameSnapshot` and `ProductSkuSnapshot` at creation/edit time so historical POs remain intact if product metadata changes.
- **Goods Receipts (`POST /api/purchase-orders/{id}/receive`, `GET /api/purchase-orders/{id}/receipts`)**:
  - Supports partial and full receiving on `Ordered` or `PartiallyReceived` POs.
  - Acquires a transaction-scoped `sp_getapplock` (`PurchaseOrder_{po.Id:N}`) to prevent concurrent over-receiving.
  - Uses `ReceiptReferenceNumber` with unique index `UX_GoodsReceipt_PO_Reference` to make retries idempotent (retrying the same reference returns the existing receipt without duplicating stock).
  - Creates a `GoodsReceipt` (`GR-{yyyyMMdd}-{6-hex}`), `GoodsReceiptLine` records, and corresponding `StockMovement` (`Type = Purchase`, `ReferenceType = "GoodsReceipt"`, `UnitCost = line.UnitCost`) ledger entries.

### 2.7 Sales Orders & Fulfillment
- **Customers (`CustomersController`)**: Admin-managed customer directory with active/inactive toggling.
- **Sales Order Lifecycle (`SalesOrdersController`, `SalesOrderLinesController`)**:
  - Statuses: `Draft -> Confirmed -> PartiallyFulfilled -> Fulfilled` (or `Cancelled`).
  - When adding a line, `UnitPrice` defaults to `product.DefaultSellingPrice ?? product.SellingPrice` if omitted (requiring explicit `UnitPrice` if no default `> 0` is configured); supplier purchase prices are never used as sales price fallbacks.
  - Updating a product's `DefaultSellingPrice` never alters existing `SalesOrderLine.UnitPrice` values.
- **Sales Order Fulfillment (`POST /api/sales-orders/{id}/fulfill`)**:
  - Supports partial and full line fulfillment on `Confirmed` or `PartiallyFulfilled` orders.
  - Acquires `sp_getapplock` on `SO_{so.Id:N}` and deterministically ordered `StockLock_{warehouseId:N}_{productId:N}` locks inside a database transaction.
  - Enforces idempotency via `FulfillmentReferenceId` stored as `StockMovement.FulfillmentReferenceNumber` with filtered unique index `UX_StockMovement_SO_FulfillmentRef`.
  - Validates physical stock under lock, records `StockMovement` (`Type = Sale`, `ReferenceType = "SalesOrder"`, `ReferenceId = "{SalesOrderNumber}#L{LineNumber}"`), and updates `QuantityFulfilled` and order status.

### 2.8 Stock Movements & Inventory Ledger
- **Append-Only Ledger (`StockMovementsController`, `StockMovementService`)**:
  - Movement types: `Purchase`, `Sale`, `AdjustmentIn`, `AdjustmentOut`, `TransferIn`, `TransferOut`.
  - Current stock is calculated dynamically from `SUM(inbound) - SUM(outbound)` in `StockMovement`.
  - **Anti-Spoofing Guard**: Direct calls to `POST /api/warehouses/{warehouseId}/stock-movements` reject `TransferIn`/`TransferOut` (must use `POST .../transfers`) and reject `ReferenceType` values `PurchaseOrder`, `GoodsReceipt`, or `SalesOrder` so PO receipts and SO fulfillments cannot be duplicated manually.
  - **Direct Purchase & Direct Sale**: Independent ad-hoc purchases and sales remain supported. A direct `Sale` with `ReferenceType == "Customer"` and a valid active `CustomerId` automatically creates a corresponding `Fulfilled` `SalesOrder` record.
  - **Inter-Warehouse Transfers (`POST /api/warehouses/{warehouseId}/stock-movements/transfers`)**: Requires `Supervisor+` role on both source and destination warehouses, validates destination category restrictions, locks `(sourceWarehouseId, productId)` via `sp_getapplock`, and creates mutually linked `TransferOut` and `TransferIn` rows (`LinkedMovementId`).
  - **Adjustments**: Require a valid active `AdjustmentReason` (matched by `AdjustmentReasonId` or `ReferenceId` note).

### 2.9 Stock Counting, Replenishment, Audit Logs, Analytics & Forecasting
- **Cycle Counting (`StockCountsController`, `StockCountService`)**: Supports `Full` and `Partial` count sessions (`InProgress -> PendingApproval -> Approved/Rejected/Cancelled`). Employees enter `CountedQuantity` and submit; Supervisors approve or reject. Approval automatically generates `AdjustmentIn`/`AdjustmentOut` `StockMovement` entries for discrepancies.
- **Replenishment (`ReplenishmentController`, `ReplenishmentService`)**: Manages per-warehouse `WarehouseProductSetting` (`ReorderPoint`, `TargetStockLevel`, `MinOrderQuantity`), computes reorder suggestions where `CurrentStock <= ReorderPoint` (`onlyBelowReorderPoint=true`), and converts suggestions into draft POs (`POST .../convert-to-po`) using the preferred supplier when available.
- **Audit Logs (`AuditLogsController`, `AuditLogService`)**: Immutable `AuditLog` records tracking stock movements, order transitions, count approvals, and administrative mutations, filterable by action, warehouse, entity, and date range.
- **Warehouse & Supplier Analytics (`AnalyticsController`, `AnalyticsService`)**:
  - Warehouse inventory valuation (`AverageInventoryCost` weighted from purchase movements / received PO lines), low-stock flags (`> 0 && <= 10`), out-of-stock flags, dormant detection (`>= 60` days without movement), top 10 moving products, and activity summaries with preset/custom date filters.
  - Supplier analytics (Admin-only): catalog count, preferred count, historical units supplied, fulfilled POs, average lead time, and per-product breakdown.
  - *Note:* Dedicated ABC classification and inventory turnover ratio endpoints are not implemented.
- **Demand Forecasting (`ForecastingController`, `ForecastingService`, `ForecastingEngine`)**:
  - Projects demand across `7`, `30`, or `90`-day horizons using up to 12 completed months of `Sale` movements (excluding cancelled `SalesOrders`) and committed open SO quantities.
  - Selects `HoltLinearTrend` (>= 5 active months), `WeightedMovingAverage` (3–4 active months), or `SimpleMovingAverage` (< 3 active months).
  - Computes trend direction (`Increasing`/`Decreasing`/`Stable`), days of coverage, stockout date, risk tier (`Critical` <=7d, `High` <=30d, `Moderate` <=90d, `Low`, `Overstocked` >180d, `NoDemand`), recommended replenishment quantity (`horizonDemand * 1.15 - available`), rolling backtest accuracy (`MAE`, `WAPE`, confidence score), and optional AI-ranked planning insights (`POST /api/forecasting/ai-insights`).
- **Dashboard (`DashboardPage.jsx`)**: Aggregates warehouse, product, supplier, customer, PO, SO, and replenishment suggestion data client-side, filtered by the user's warehouse permissions.

### 2.10 AI Assistant
Documented in full in [Section 7](#7-ai-assistant).

---

## 3. System Architecture

### Backend Architecture (3-Tier Clean/Layered Solution)
```
+-------------------------------------------------------------------+
|                   InventoryManagementSystem.API                   |
|  Controllers (27), Authorization Handlers, Program.cs Middleware  |
|  (JWT, RateLimiter, CORS, ForwardedHeaders, ExceptionHandler)     |
+---------------------------------+---------------------------------+
                                  |
                                  v
+-------------------------------------------------------------------+
|                 InventoryManagementSystem.Business                |
|  Domain Services, Generators (SKU/Code/Order#), ForecastingEngine |
|  AI AssistantService, OpenRouterClient, 11 AI Tools, Proposals    |
+---------------------------------+---------------------------------+
                                  |
                                  v
+-------------------------------------------------------------------+
|                InventoryManagementSystem.DataAccess               |
|  InventoryDbContext (26 entities), ApplicationIdentityDbContext   |
|  EF Core Migrations, SqlConnectionRetryInterceptor, Seeders       |
+---------------------------------+---------------------------------+
                                  |
                                  v
+-------------------------------------------------------------------+
|                     Azure SQL / SQL Server                        |
+-------------------------------------------------------------------+
```

### Frontend Architecture (`inventory-frontend/src/`)
- **Entry & Providers (`App.jsx`)**: Wraps `BrowserRouter` in `ThemeProvider` (dark/light `.dark` class persisted to `stockly_theme`), `AuthProvider` (JWT session, `localStorage` persistence, `/api/auth/me` profile sync on mount/window focus, expiry auto-logout timer, `inventory:authorization` event listener), and `AssistantProvider` (chat state, SSE streaming, 90s abort timeout).
- **Routing & Shell**: Public `/login` route; all other 18 routes are lazy-loaded via `React.lazy`/`Suspense` inside `<ProtectedRoute><Layout>...</Layout></ProtectedRoute>`. `Layout` coordinates the desktop `Navbar`, fixed/slide-over `Sidebar` (5 role-filtered groups), `CommandPalette`, and floating `AssistantDrawer`.
- **Service Layer (`src/services/`)**: Centralized Axios client (`api.js`) pointing to `VITE_API_BASE_URL` (fallback `http://localhost:5068/api`), attaching `Authorization: Bearer <jwt_token>` on requests and dispatching `AccessDialog` authorization events on `401`/`403` responses (excluding `/auth/login`). Streaming AI chat uses native `fetch` with `ReadableStream` SSE parsing in `assistantService.js`.

### Authentication & Request Data Flow
1. User submits credentials to `POST /api/auth/login` (rate-limited at 20 req/min/IP).
2. `AuthenticationService` verifies `ApplicationUser` via Identity + lockout policy; `JwtTokenGenerator` issues an HMAC-SHA256 JWT containing `sub`, `NameIdentifier`, `email`, `Name`, `jti`, and `Role` claims.
3. Frontend saves `jwt_token` and `user_info` in `localStorage`, then fetches `GET /api/auth/me` to hydrate `hasGlobalAccess` and `warehouseAssignments`.
4. Subsequent API requests pass the Bearer token. `JwtBearer` validates issuer, audience, signing key, and lifetime (`ClockSkew = TimeSpan.Zero`). Warehouse-scoped endpoints evaluate `WarehouseRoleHandler` or `WarehouseAccess`.
5. No refresh-token mechanism exists; when `expiresAt` elapses or a `401` is returned, the frontend clears the session and prompts re-authentication.

### Background Processing & Startup
- **No `IHostedService` / background worker jobs** are registered.
- At startup, `Program.cs` runs `IdentitySeeder.SeedAsync` synchronously inside a DI scope (with an 85s timeout) to ensure roles and the initial admin account exist. It also supports a CLI mode (`--seed-development-users [--rollback]`) for local dev seeding.

---

## 4. Technology Stack

| Category | Technology & Version | Purpose |
| :--- | :--- | :--- |
| **Backend** | .NET `8.0` (`net8.0`), ASP.NET Core Web API, `Swashbuckle.AspNetCore` `6.6.2` | REST API, dependency injection, rate limiting, health checks, Swagger (Dev only) |
| **Frontend** | React `19.2.8`, React Router `7.18.4`, Vite `8.3.0`, Tailwind CSS `4.3.3` (`@tailwindcss/postcss`), `lucide-react` `1.57.0`, Axios `1.20.0` | Responsive SPA, client-side routing, utility styling with dark/light theme, icons, HTTP client |
| **Database** | SQL Server / Azure SQL Database | Relational persistence, filtered unique indexes, transaction-scoped `sp_getapplock` |
| **ORM & Data Access** | Entity Framework Core `8.0.0` (`Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`) | Code-first/migration-driven schema management, LINQ queries, `SqlConnectionRetryInterceptor` |
| **Auth & Security** | `Microsoft.AspNetCore.Authentication.JwtBearer` `8.0.0`, `System.IdentityModel.Tokens.Jwt` `8.21.0`, ASP.NET Core Identity, DataProtection | Stateless JWT Bearer auth, password/lockout enforcement, warehouse-scoped authorization |
| **AI Integration** | OpenRouter REST/SSE API (`nvidia/nemotron-3-ultra-550b-a55b:free`, fallback `nvidia/nemotron-3.5-super-vl:free`) | Natural-language tool-calling inventory assistant and demand-forecast insight ranking |
| **Background Processing** | None (`IHostedService` not used) | Startup seeding runs synchronously; all workflows execute within request/transaction scope |
| **Testing** | `xUnit` `2.5.3`, `Microsoft.NET.Test.Sdk` `17.8.0`, `Microsoft.AspNetCore.Mvc.Testing` `8.0.0`, `EF Core InMemory` `8.0.0`, `coverlet.collector` `6.0.0`, Node `node:test` | Backend unit/integration/concurrency tests and frontend smoke/utility tests |
| **Deployment & Infra** | Docker (`sdk:8.0` / `aspnet:8.0`), GHCR (`ghcr.io`), Azure Container Apps, Azure Static Web Apps, Azure SQL Database, GitHub Actions | Multi-stage non-root containerization, OIDC CD pipeline, zero/low-cost serverless cloud hosting |
| **Dev Tools** | `dotnet-ef` `8.0.11` (`dotnet-tools.json`), ESLint `10.10.0`, `InventoryManagementSystem.slnx` (.NET 9+ SDK builds `.slnx` in CI) | EF Core migrations/scripting, frontend linting, unified solution builds |

---

## 5. Important Technical Decisions

| Area | Decision | Reasoning (Verified vs. Inferred) |
| :--- | :--- | :--- |
| **Inventory Ledger** | Append-only `StockMovement` table; stock computed dynamically (`SUM(in) - SUM(out)`) rather than a mutable balance column, guarded by `sp_getapplock`. | **Verified (`README.md`, `docs/PLAN.md`, `StockMovementService.cs`):** Prevents race conditions, negative stock, and lost updates while preserving a full audit trail. Covered by `IX_StockMovement_WarehouseId_ProductId_Covering`. |
| **Procurement & Costing** | Replaced virtual external supplier stock (`SupplierStockMovement`/ATP) with commercial-only `SupplierProduct` + explicit `GoodsReceipt`/`GoodsReceiptLine` documents + `StockMovement.UnitCost` & `PurchaseOrderLine` product snapshots. | **Verified (`docs/PLAN.md`, `PurchaseOrderService.cs`):** Real-world suppliers do not expose live warehouse stock; receipts establish auditable receiving documents and historical unit cost snapshots. |
| **Idempotency** | Client-persisted `ReceiptReferenceNumber` (`UX_GoodsReceipt_PO_Reference`) and `FulfillmentReferenceId` (`UX_StockMovement_SO_FulfillmentRef`), plus `idempotencyUtils.js` in frontend modals. | **Verified (`PurchaseOrderService.cs`, `SalesOrderService.cs`, `idempotencyUtils.js`):** Prevents duplicate stock movements on HTTP retries, timeouts, or double-clicks without blocking legitimate subsequent partial deliveries. |
| **Multi-Warehouse Architecture** | **Option A: Single-company, multi-warehouse** (no `Organization`/`Tenant` entity or tenant query filters). | **Verified (`docs/PLAN.md`):** Explicitly chosen so one company operates multiple warehouses with `Admin` global oversight and per-warehouse `WarehouseAssignment` roles. |
| **Three-Level Pricing** | Separate `SupplierProduct.LastPurchasePrice` (vendor offer), `StockMovement.UnitCost` (ledger cost), and `Product.DefaultSellingPrice` / `WarehouseProductSetting.SellingPrice` (sales price). | **Verified (`FINALPLAN.md`, `SalesOrderService.cs`):** Prevents supplier purchase prices from ever leaking into customer sales order defaults; historical `SalesOrderLine.UnitPrice` is immutable once saved. |
| **SQL Resiliency** | Custom `SqlConnectionRetryInterceptor` (4 exponential retries on `ConnectionOpening`) with EF Core's `EnableRetryOnFailure` explicitly **disabled**. | **Verified (`SqlConnectionRetryInterceptor.cs`, `SqlConnectionResiliencyTests.cs`):** Handles Azure SQL Serverless auto-pause wakeups (~30–60s) on connection open without conflicting with explicit `BeginTransactionAsync()` + `sp_getapplock`. |
| **EF Core Migrations** | Separate `ApplicationIdentityDbContext` (3 migrations) and `InventoryDbContext` (`InitialInventoryBaseline` + 3 incremental migrations, `ProductVersion = 8.0.0`). | **Inferred/Observed (`Migrations/*`):** Allows non-destructive upgrades of an existing pre-Phase 3 production Azure SQL database by recording the baseline and applying incremental DDL idempotently. |
| **AI Integration** | OpenRouter `:free` models with tool-calling + human-in-the-loop proposal cards rather than autonomous writes. | **Verified (`AssistantService.cs`, `DEPLOYMENT_PLAN.md`):** Eliminates AI hosting cost while guaranteeing an LLM cannot mutate inventory or orders without explicit `Supervisor+` approval. |

---

## 6. Database & Data Model

### Core Entities & Relationships
- **Identity (`ApplicationIdentityDbContext`)**: `ApplicationUser` (extends `IdentityUser` with `FullName`, `IsActive`, `CreatedAt`) + standard ASP.NET Identity tables.
- **Master Catalog**: `Category`, `Brand`, `UnitOfMeasure`, `Product` (FKs to Category, Brand, UnitOfMeasure with `DeleteBehavior.Restrict`, unique `SKU`), `AdjustmentReason`, `Customer`.
- **Warehouses & Access**: `Warehouse` (unique `Code`, `CanAcceptAllCategories`), `WarehouseAssignment` (unique `(UserId, WarehouseId)`, `Role`), `WarehouseCategoryRestriction`, `WarehouseProductSetting` (reorder point, target stock, min order qty, optional warehouse selling price).
- **Suppliers & Procurement**: `Supplier`, `SupplierCategoryCapability`, `SupplierBrandCapability`, `SupplierProduct` (unique `(SupplierId, ProductId)`, single active `IsPreferred` per product), `PurchaseOrder`, `PurchaseOrderLine`, `GoodsReceipt`, `GoodsReceiptLine` (1:1 with `StockMovement`). *(Legacy `SupplierStockMovement` table remains in baseline schema.)*
- **Sales & Counting**: `SalesOrder`, `SalesOrderLine`, `StockCountSession`, `StockCountItem`.
- **Ledger & Governance**: `StockMovement` (FKs to `Product`, `Warehouse`, optional `AdjustmentReason`, self-referencing `LinkedMovementId` for transfers), `AuditLog`, `PurchaseOrderProposalOutcome`.

### Key Data Flows
1. **Purchasing -> Goods Receipt -> Inventory**:
   `PurchaseOrder` (`Draft` -> `Ordered`) -> `POST .../receive` acquires `sp_getapplock` -> validates `ReceiptReferenceNumber` idempotency & remaining quantities -> inserts `GoodsReceipt` + `GoodsReceiptLine` + `StockMovement` (`Type = Purchase`, `ReferenceType = "GoodsReceipt"`, `UnitCost = line.UnitCost`) -> updates `PurchaseOrderLine.QuantityReceived` and `PurchaseOrder.Status` (`PartiallyReceived` / `Received`).
2. **Sales Order -> Fulfillment -> Inventory**:
   `SalesOrder` (`Draft` -> `Confirmed`) -> `POST .../fulfill` acquires `sp_getapplock` on SO and `(WarehouseId, ProductId)` -> validates `FulfillmentReferenceNumber` idempotency & available physical stock -> inserts `StockMovement` (`Type = Sale`, `ReferenceType = "SalesOrder"`, `ReferenceId = "{OrderNumber}#L{LineNumber}"`) -> updates `SalesOrderLine.QuantityFulfilled` and `SalesOrder.Status` (`PartiallyFulfilled` / `Fulfilled`).
3. **Stock Movements & Inventory Balances**:
   Physical stock for `(WarehouseId, ProductId)` is always derived from `StockMovement`: `(Purchase + AdjustmentIn + TransferIn) - (Sale + AdjustmentOut + TransferOut)`. Outbound movements and transfers lock `(WarehouseId, ProductId)` via `sp_getapplock` before checking balance and inserting rows.

---

## 7. AI Assistant

### Capabilities & Tooling
`AssistantService` exposes **11 tools** via OpenRouter function calling (up to `6` tool-call iterations per turn):
- **9 Read-Only Query Tools**: `get_products`, `get_warehouse_inventory`, `get_low_stock_and_replenishment`, `get_stock_movements`, `get_purchase_orders`, `get_sales_orders`, `get_stock_counts`, `get_audit_logs`, `get_demand_forecasts`.
- **2 Proposal Preparation Tools**: `prepare_purchase_order_proposal`, `prepare_sales_order_proposal` (capped at 5 proposals per turn).

Users can ask natural-language questions about stock levels, valuations, low-stock items, order statuses, movements, stock counts, audit logs, and demand forecasts, or ask the assistant to draft purchase/sales order proposals. Role-aware suggested prompts are provided via `GET /api/assistant/suggested-prompts`.

### Conversation, Context & Security
- **Stateless Backend**: Chat history is not stored in SQL Server. `AssistantContext.jsx` keeps messages in React state and sends up to the last **8** non-empty turns (`request.History.TakeLast(8)`) per request.
- **Context & Scope Injection**: `AssistantController.GetSecurityContextAsync` builds `AssistantSecurityContext` from JWT claims (`UserId`, `UserEmail`, `IsAdmin`, `AssignedWarehouseNames`). Every tool queries `InventoryDbContext` through `AssistantWarehouseScope`, preventing cross-warehouse data leakage even if prompted to ignore rules.
- **No Autonomous Writes**: AI tools **never** write to the database. Proposal tools construct in-memory proposal cards (`PurchaseOrderProposalCard` / `SalesOrderProposalCard`) in the UI. A draft order is only persisted when an authorized `Supervisor+` user clicks **Approve and create draft**, invoking `PurchaseOrderProposalsController` or `SalesOrderProposalsController`.

### Model Access, Error Handling & Limitations
- **Model Routing (`OpenRouterClient`)**: Calls `https://openrouter.ai/api/v1/chat/completions` using primary model `nvidia/nemotron-3-ultra-550b-a55b:free` and automatically falls back to `nvidia/nemotron-3.5-super-vl:free` on HTTP `429` rate limits (or `408` timeouts before the first streaming chunk).
- **Rate Limits & Quotas**: Backend `"ai"` rate limiter enforces `15` requests/minute/user (`RateLimiting:AiPermitPerMinute`). OpenRouter free-tier daily quota exhaustion (`metadata.limit_source == "openrouter_free_tier_daily"` or `"free-models-per-day"`) returns a clear user-facing reset message.
- **Timeouts**: Backend `HttpClient` timeout is `75s` (streaming: `25s` first chunk, `30s` read idle, `75s` total); frontend `AssistantContext` applies a `90s` `AbortController` timeout.
- **Limitations**: Depends on external OpenRouter `:free` model availability/daily caps; conversation history resets on page reload; AI forecasting insights (`POST /api/forecasting/ai-insights`) fall back to deterministic local statistical summaries (`Source = "Statistical"`) if OpenRouter is unavailable.

---

## 8. Testing & Quality

### Backend Test Suite (`InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj`)
- **Structure**: `30` test files containing `165` `[Fact]`/`[Theory]` methods using `xUnit 2.5.3`, `WebApplicationFactory<Program>` (`CustomWebApplicationFactory` + `TestAuthHandler`), and `EF Core InMemory`. No `[Trait]` attributes are used; CI filters by `FullyQualifiedName`.
- **Unit & InMemory Integration Tests (24 files + mixed InMemory cases)**: Cover authentication, `WarehouseRoleHandler` RBAC & anti-enumeration (`RouteSmokeTests` — 34 cases), order lifecycles, duplicate movement idempotency, default selling prices, stock counts, replenishment, audit logs, `ForecastingEngine` math, AI assistant security/streaming/proposals (`MockOpenRouterClient`), `OpenRouterClient` `429` fallback, rate limiting, CORS, `/health`, and demo account protection.
- **Real SQL Server Tests (6 files with `Server=localhost` / `Server=.` cases)**: `AgentProposalSqlTests`, `StockConcurrencyIntegrationTests`, `StockTransferTransactionIntegrationTests` (with `FailureInjectionInterceptor`), `SalesOrderLifecycleTests`, `DirectSaleOrderSyncTests`, and `DeploymentPreparationTests` (verifies `MigrateAsync()` on empty SQL Server, upgrades a pre-Phase 3 seeded DB to `GoodsReceipt`, and exports `Database/init_azure_sql_schema.sql`).

### Frontend Tests (`inventory-frontend/`)
- Uses Node's built-in `node:test` and `node:assert/strict` (no Jest/Vitest):
  - `src/utils/idempotencyUtils.test.js` (reference persistence across retries/reopens)
  - `src/context/warehousePermissions.test.js` (role hierarchy & route permissions)
  - `src/routes.smoke.test.js` (route declarations & `navigationShortcuts` coverage)
- Plus `npm run lint` (`eslint .`) and `npm run build` (`vite build`).

### CI Verification
- **`.github/workflows/ci-verify.yml` (`CI Build & Docker Verification`)**: Runs on `push`/`pull_request` to `main`:
  - Backend: Installs .NET `8.0.x` + `9.0.x` SDKs (for `.slnx`), builds Release, runs all InMemory/unit tests (excluding the 6 real-SQL-Server test patterns), builds the Docker image, and verifies non-root `id -u != 0`.
  - Frontend: Runs `npm ci`, `npm run build`, `node --test src/routes.smoke.test.js`, and verifies `dist/staticwebapp.config.json`.
- *Note:* Tests were not re-executed during this read-only documentation task.

---

## 9. Deployment & Production

### Hosting & Infrastructure
- **Frontend**: **Azure Static Web Apps** (`lively-rock-0fea8bc10`, Free tier) serving the Vite `dist/` bundle with `public/staticwebapp.config.json` SPA fallback rules.
- **Backend**: **Azure Container Apps** (`ca-inventory-api` in resource group `rg-inventory-demo`, Consumption plan, target port `8080`, non-root `USER $APP_UID`).
  - Configured API URL (from `.github/workflows/azure-static-web-apps-lively-rock-0fea8bc10.yml`): `https://ca-inventory-api.ashymoss-e2752cb9.centralus.azurecontainerapps.io/api` (Health endpoint: `/health`).
- **Database**: **Azure SQL Database** (`InventoryManagementDb` on `sql-inventory-demo-2026.database.windows.net`, serverless tier).
- **Container Registry**: **GitHub Container Registry (`ghcr.io/anasaburshaid/inventory-api`)**, multi-stage Dockerfile (`sdk:8.0` -> `aspnet:8.0`).

### CI/CD Workflows
1. **`.github/workflows/backend-cd.yml` (`Backend CD (GHCR & Azure)`)**: Triggered on backend path changes to `main`. Runs `test-backend` -> `publish-ghcr` (pushes `sha-<short>` and `latest` tags) -> `deploy-azure` (uses `azure/login@v2` OIDC with `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, updates `ca-inventory-api` with the exact SHA image, and polls `https://<fqdn>/health` up to 12 times for HTTP `200`).
2. **`.github/workflows/azure-static-web-apps-lively-rock-0fea8bc10.yml`**: Builds `./inventory-frontend` with `VITE_API_BASE_URL` and deploys to Azure Static Web Apps using `AZURE_STATIC_WEB_APPS_API_TOKEN_LIVELY_ROCK_0FEA8BC10`.

### Configuration, Health Checks, CORS & Security
- **Required Configuration / Secret Names** (values omitted):
  - Backend: `ConnectionStrings:DefaultConnection`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey`, `Jwt:ExpirationMinutes`, `InitialAdmin:Email`, `InitialAdmin:Password`, `InitialAdmin:FullName`, `Cors:AllowedOrigins`, `RateLimiting:AuthPermitPerMinute`, `RateLimiting:AiPermitPerMinute`, `OPENROUTER_API_KEY` (also checks `OPENROUTER_API-KEY` and `OpenRouter:ApiKey`).
  - Frontend: `VITE_API_BASE_URL`.
- **Security Hardening**: `UseForwardedHeaders()` (`ForwardLimit = 1`) for accurate client IP rate limiting behind Azure's reverse proxy, strict `Cors:AllowedOrigins` (`AllowCredentials()`), `UseHsts()` + `UseHttpsRedirection()`, `UseExceptionHandler` stripping stack traces in Production, `.dockerignore` excluding `.env` and `appsettings.Development.json`, and anonymous `/health` probe.

---

## 10. Project Challenges & Engineering Highlights

1. **Preventing Race Conditions & Duplicate Stock Movements**:
   - *Challenge:* Concurrent sales or network retries on partial PO receipts / SO fulfillments could oversell stock or double-post ledger entries.
   - *Solution:* Transaction-scoped SQL Server `sp_getapplock` (`PurchaseOrder_{id}`, `SO_{id}`, and deterministically ordered `StockLock_{warehouseId}_{productId}`) combined with client-persisted idempotency keys (`idempotencyUtils.js`) and filtered unique indexes (`UX_GoodsReceipt_PO_Reference`, `UX_StockMovement_SO_FulfillmentRef`).
2. **Transitioning from Virtual Supplier Stock to Real Procurement & Costing**:
   - *Challenge:* Early iterations modeled virtual `SupplierStockMovement` ATP blocking, which did not match real purchasing workflows or preserve historical costs/names.
   - *Solution:* Introduced `GoodsReceipt` / `GoodsReceiptLine`, `StockMovement.UnitCost`, and `PurchaseOrderLine` product snapshots while keeping backward-compatible schema migration paths.
3. **Safe Production EF Core Migration on a Live Seeded Azure SQL Database**:
   - *Challenge:* `InventoryDbContext` initially lacked migrations, and `20261209160229_AddGoodsReceiptAndCostSnapshots` hit a SQL type-conversion issue when joining `StockMovement.ReferenceId` (`nvarchar(100)`) to `PurchaseOrder.Id` (`uniqueidentifier`).
   - *Solution:* Created `InitialInventoryBaseline`, patched the backfill join with `CAST(c.PurchaseOrderId AS nvarchar(100))`, and validated the upgrade path with `PrePhase3SeededSqlServerDatabase_UpgradesToGoodsReceiptMigrationWithoutDataLoss_OnRealSqlServer`.
4. **Azure SQL Serverless Cold Starts vs. Explicit Transactions**:
   - *Challenge:* Azure SQL Serverless auto-pause causes transient open failures, but EF Core's `EnableRetryOnFailure` conflicts with explicit user transactions (`sp_getapplock`).
   - *Solution:* Implemented `SqlConnectionRetryInterceptor` to attach `SqlConfigurableRetryFactory` exclusively on connection open (`4` tries, `5s–30s` backoff) while keeping EF command/transaction retries disabled.
5. **Securing a Free-Tier Streaming AI Assistant**:
   - *Challenge:* Free OpenRouter models experience `429` rate limits and stream stalls, and LLMs must never bypass warehouse RBAC or mutate data unapproved.
   - *Solution:* Implemented primary/fallback model switching, multi-stage stream timeouts (`25s`/`30s`/`75s`), server-side `AssistantWarehouseScope` enforcement inside all 11 tools, and interactive UI proposal cards requiring explicit `Supervisor+` approval.

---

## 11. Current Project Status

### Implemented & Working
- Full `.NET 8` backend (27 controllers, JWT + warehouse-scoped RBAC, append-only ledger, PO/GoodsReceipt, SO/Fulfillment, Transfers, Stock Counts, Replenishment, Audit Logs, Analytics, Forecasting, AI Assistant with streaming & proposal cards).
- Full `React 19` + `Tailwind v4` responsive frontend (18 protected pages + login, dark/light mode, command palette, order workbenches, idempotency helpers).
- Production Docker + GitHub Actions CI/CD pipelines deploying to Azure Container Apps, Azure Static Web Apps, and Azure SQL.

### Incomplete, Planned & Technical Debt
- **UI/UX Simplification (Next Planned Work)**: User-requested frontend-only navigation, tab ordering, and onboarding clarity improvements (not yet started).
- **Documented Backlog (`FINALPLAN.md`, `DEPLOYMENT_PLAN.md`)**: `DEPLOYMENT_PLAN.md` Section 9 production verification checklist remains unchecked in-repo, and `FINALPLAN.md` tracks remaining polish/bug/feature items (`BUG-01..11`, `DESIGN-01..11`, `FEATURE-01..10`, e.g., dormant inventory metric tuning and UI dead-control cleanup).
- **Stale Documentation**: `README.md` and `docs/PLAN.md` still contain older statements (e.g., claiming `Dockerfile`, CI, or `InventoryDbContext` migrations do not yet exist) that have since been implemented.
- **Testing & Operational Gaps**:
  - Real SQL Server concurrency/migration tests are excluded from GitHub Actions Ubuntu CI and must be run locally against SQL Server.
  - Frontend lacks automated component/E2E tests (only 3 `node:test` utility/route smoke files + ESLint + Vite build).
  - Production relies on free-tier cold starts (Azure SQL auto-pause, Container App scale-to-zero) and OpenRouter `:free` daily limits.
  - No `LICENSE` file or third-party security audit is present in the repository.
