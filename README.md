# Stockly — Multi-Warehouse Inventory & Operations Platform

**Stockly** is a full-stack **multi-warehouse inventory, procurement, sales, and demand-forecasting platform** built with **ASP.NET Core 8**, **Entity Framework Core 8**, **Microsoft SQL Server**, and **React 19**.

Designed around an **append-only stock movement ledger**, **SQL Server transaction-scoped application locks (`sp_getapplock`)**, **warehouse-scoped role-based access control**, **idempotent order fulfillment and receiving**, and an **AI Inventory & Operations Assistant** powered by server-side tool-calling over live warehouse data.

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/aspnet/core/)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4)](https://learn.microsoft.com/en-us/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server%20%2F%20Azure%20SQL-Database-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/en-us/sql-server)
[![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![Vite](https://img.shields.io/badge/Vite-8-646CFF?logo=vite&logoColor=white)](https://vite.dev/)
[![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-4-06B6D4?logo=tailwindcss&logoColor=white)](https://tailwindcss.com/)
[![Docker](https://img.shields.io/badge/Docker-GHCR-2496ED?logo=docker&logoColor=white)](https://www.docker.com/)

---

## Table of Contents

1. [Live Demo & Repository Links](#live-demo--repository-links)
2. [Key Features](#key-features)
3. [Screenshots & Application Preview](#screenshots--application-preview)
4. [Technology Stack](#technology-stack)
5. [Architecture & System Design](#architecture--system-design)
6. [Key Engineering Decisions](#key-engineering-decisions)
7. [Getting Started](#getting-started)
8. [Project Structure](#project-structure)
9. [API Documentation](#api-documentation)
10. [Security & Engineering Practices](#security--engineering-practices)
11. [Testing](#testing)
12. [Deployment](#deployment)
13. [Roadmap](#roadmap)
14. [License](#license)

---

## Live Demo & Repository Links

- **GitHub Repository:** [https://github.com/AnasAburshaid/Stockly](https://github.com/AnasAburshaid/Stockly)
- **Deployed Backend API Health Check:** `https://ca-inventory-api.ashymoss-e2752cb9.centralus.azurecontainerapps.io/health`
- **Frontend Hosting:** Deployed on **Azure Static Web Apps** (workflow: `.github/workflows/azure-static-web-apps-lively-rock-0fea8bc10.yml`)

*(For security, public demo credentials are not stored in this repository.)*

---

## Key Features

### Multi-Warehouse Inventory & Ledger Accounting
- **Append-Only Stock Movement Ledger**: On-hand stock is calculated from immutable `StockMovement` records (`Purchase`, `Sale`, `AdjustmentIn`, `AdjustmentOut`, `TransferIn`, `TransferOut`) rather than mutable balance columns.
- **Atomic Inter-Warehouse Transfers**: Paired `TransferOut` and `TransferIn` movements execute inside a single database transaction with mutual `LinkedMovementId` references and destination category eligibility checks. Recent frontend fixes also added inline transfer error reporting, automatic destination selection, and quantity/stock validation.
- **Physical Stock Counts & Reconciliation**: Structured cycle-counting sessions (`StockCountSession`, `StockCountItem`) with variance tracking and compensating adjustment movements upon approval.
- **Warehouse Category Eligibility**: Configure each facility to accept all categories or only approved categories (`WarehouseCategoryRestriction`).

### Procurement, Receiving & Sales Lifecycles
- **Purchase Orders & Goods Receipts**: Full lifecycle (`Draft -> Ordered -> PartiallyReceived -> Received`) with line-level draft editing, partial receiving, `GoodsReceipt` records with unit-cost snapshots, and supplier catalog pricing (`SupplierProduct`).
- **Sales Orders & Direct POS Separation**: Full lifecycle (`Draft -> Confirmed -> PartiallyFulfilled -> Fulfilled`) with partial fulfillment/dispatch, physical stock validation under lock, product `DefaultSellingPrice` suggestions (with per-order override), and a separate direct POS sale workflow.
- **Idempotency & Duplicate Prevention**: Fulfillment and goods-receipt workflows enforce reference-based idempotency (`FulfillmentReferenceNumber`, pending client reference IDs) to prevent duplicate stock movements from retries or double submissions.
- **Interactive Order Creation Workbench**: Split-pane React workbench (`OrderCreateWorkbench`) with searchable partner selectors, product catalog filtering, live per-warehouse on-hand stock visibility, and single-scroll mobile tab switching (`Details & Products` / `Order Cart`).
- **Supplier Management**: Supplier directories, preferred-vendor flags, lead times, brand/category capability matrices, and supplier stock tracking.

### Replenishment, Forecasting & Analytics
- **Demand Forecasting**: Statistical demand forecasting (`ForecastingController`, `ForecastingService`) using historical movement and sales data to project demand and stockout risk per product and warehouse.
- **Replenishment Planning**: Reorder-threshold monitoring, warehouse product settings, and reorder recommendations (`ReplenishmentController`).
- **Operational Analytics**: Inventory valuation, stock health, and order/movement reporting (`AnalyticsController`).

### AI Capabilities
- **AI Inventory Assistant**: Conversational assistant (`POST /api/assistant/chat` and SSE streaming `POST /api/assistant/chat-stream`) backed by OpenRouter (`HttpClient`) and **11 server-side tools** (`GetProductsTool`, `GetWarehouseInventoryTool`, `GetLowStockAndReplenishmentTool`, `GetStockMovementsTool`, `GetPurchaseOrdersTool`, `GetSalesOrdersTool`, `GetStockCountsTool`, `GetAuditLogsTool`, `GetDemandForecastsTool`, `PreparePurchaseOrderProposalTool`, `PrepareSalesOrderProposalTool`). Every tool executes inside the caller's warehouse-scoped `SecurityContext`.
- **AI Purchase & Sales Order Proposals**: Analyzes inventory gaps and supplier catalogs to generate structured, human-reviewable Purchase Order and Sales Order proposals (`PurchaseOrderProposalsController`, `SalesOrderProposalsController`) without auto-committing orders.

### Mobile-Responsive UX & Navigation
- **Role-Based Organized Sidebar**: Grouped into **Overview & Insights**, **Operations** (Purchase Orders, Sales Orders, Stock Movements, Stock Counting), **Catalog & Facilities**, and **Administration & Audit**, filtered dynamically by user permissions.
- **Mobile-First Interactions**: Touch-friendly (`44px+`) action targets, `text-base` inputs on mobile to prevent iOS Safari auto-zoom, full-height `100dvh` sheets with `overscroll-contain`, and dedicated mobile card layouts replacing wide tables on small screens.

---

## Screenshots & Application Preview

| Login Screen | Dashboard & Command Center |
|---|---|
| ![Login Screen](Screenshots/LogIn.png) | ![Dashboard](Screenshots/Dashboard.png) |

| Warehouses & Facilities | Stock Movements & Transfers |
|---|---|
| ![Warehouses](Screenshots/Warehouse.png) | ![Stock Movements](Screenshots/StockMovement.png) |

| Demand Forecasting | AI Inventory Assistant |
|---|---|
| ![Demand Forecasting](Screenshots/Demand.png) | ![AI Assistant](Screenshots/AiAssistant.png) |

| Audit Trail & Compliance |
|---|
| ![Audit Trail](Screenshots/Audit.png) |

---

## Technology Stack

| Layer | Technologies |
|---|---|
| **Backend API** | C#, .NET 8, ASP.NET Core Web API, Swashbuckle (Swagger/OpenAPI) |
| **Data & Persistence** | Entity Framework Core 8, Microsoft SQL Server / Azure SQL, `sp_getapplock` |
| **Auth & Security** | ASP.NET Core Identity, JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`, `System.IdentityModel.Tokens.Jwt`) |
| **AI Integration** | OpenRouter Chat Completions & SSE Streaming (`HttpClient`), Server-Side Tool Registry |
| **Frontend SPA** | React 19, Vite 8, Tailwind CSS 4, React Router 7, Axios, Lucide React |
| **Testing & Tooling** | xUnit, `WebApplicationFactory`, EF Core InMemory, SQL Server integration tests, Node `node:test`, ESLint |
| **Container & Cloud** | Docker (non-root ASP.NET 8 runtime), GHCR, Azure Container Apps, Azure Static Web Apps, Azure SQL, GitHub Actions |

---

## Architecture & System Design

The solution follows a layered architecture across three backend projects, an integration test project, and a React 19 SPA:

```mermaid
flowchart TB
    Client["React 19 SPA (Vite + Tailwind CSS)"]
    API["InventoryManagementSystem.API<br/>Controllers, JWT Auth, Warehouse Policies, Swagger"]
    Business["InventoryManagementSystem.Business<br/>Domain Services, Lifecycles, Forecasting, AI Tool Orchestrator"]
    Data["InventoryManagementSystem.DataAccess<br/>EF Core DbContexts, Migrations, Entities, Identity"]
    DB[("SQL Server / Azure SQL<br/>StockMovement Ledger + sp_getapplock")]
    LLM["OpenRouter API<br/>Tool-Calling & SSE Streaming"]

    Client -->|"HTTPS / REST + SSE + JWT"| API
    API --> Business
    Business --> Data
    Data --> DB
    Business -->|"Server-Side Tool Loop"| LLM
```

### Layer Responsibilities & Dependency Flow

- **`InventoryManagementSystem.DataAccess` (Domain & Persistence)**: Contains domain entities, enums (`StockMovementType`, `WarehouseAssignmentRole`, `StockCountStatus`), ASP.NET Core Identity models (`ApplicationUser`, `IdentitySeeder`), EF Core contexts (`InventoryDbContext`, `ApplicationIdentityDbContext`), and EF Core migrations (`Persistence/Migrations` and `Identity/Migrations`).
- **`InventoryManagementSystem.Business` (Application & Services)**: Implements order lifecycles, goods receipts, stock ledger validation, `sp_getapplock` concurrency locking, demand forecasting, replenishment, and AI assistant tool orchestration. Depends on `DataAccess`, never on `API`.
- **`InventoryManagementSystem.API` (Presentation & Composition)**: Exposes **27 REST/SSE controllers**, configures dependency injection, JWT authentication, warehouse authorization policies (`RequireWarehouseManager`, `RequireWarehouseSupervisor`, `RequireWarehouseEmployee`), health checks (`/health`), CORS, and Swagger.
- **`inventory-frontend` (Client SPA)**: React 19 + Vite SPA communicating with the API via Axios with JWT interceptors and role/warehouse-aware UI guards.

### Order Lifecycle & Concurrency Flow

```mermaid
sequenceDiagram
    participant U as Operator (React UI)
    participant A as API Controller + Auth Policy
    participant S as Order / Stock Service
    participant D as SQL Server (sp_getapplock + Ledger)

    U->>A: 1. Create Order (Draft)
    A->>S: Validate partner, warehouse, lines
    S->>D: Persist Order (Status = Draft, Stock unchanged)
    U->>A: 2. Confirm / Submit Order
    A->>S: Transition Draft -> Confirmed / Ordered
    U->>A: 3. Receive (PO) / Fulfill (SO)
    A->>S: Authorize user against WarehouseId
    S->>D: BEGIN TRAN + EXEC sp_getapplock (WarehouseId + ProductId)
    D-->>S: Lock acquired
    S->>D: Compute on-hand stock from StockMovement ledger
    S->>D: Validate idempotency, remaining qty & non-negative stock
    S->>D: Insert StockMovement + Receipt/Snapshot + update Order -> COMMIT
```

---

## Key Engineering Decisions

1. **Append-Only Movement Ledger vs. Mutable Stock Columns**: Stock levels are computed from `StockMovement` rows rather than updated in place on a balance column. Historical movements are never mutated; corrections are recorded as compensating movements, preserving a complete audit trail.
2. **SQL Server `sp_getapplock` for Concurrency Control**: Outbound stock deductions, sales order fulfillments, stock count reconciliations, and transfers open an explicit transaction and acquire a transaction-owned `sp_getapplock` scoped to `(WarehouseId, ProductId)` before reading on-hand stock, preventing concurrent requests from overselling.
3. **Atomic Stock Transfers**: `TransferStockAsync` locks source stock, validates destination warehouse eligibility, and inserts linked `TransferOut` and `TransferIn` records inside one transaction so partial transfers cannot persist.
4. **Warehouse-Scoped RBAC**: `Admin` is a global role, whereas `Manager`, `Supervisor`, and `Employee` are warehouse-local roles backed by `WarehouseAssignment`. `WarehouseRoleHandler` evaluates permissions against the target warehouse resource rather than trusting client-supplied role or warehouse flags.
5. **Idempotency & Inventory Consistency**: Sales order fulfillment and purchase order goods receipts track reference identifiers (`FulfillmentReferenceNumber`, client-persisted pending receipt references) so network retries or repeated submissions do not generate duplicate stock movements.
6. **Server-Side AI Tool Execution & Human Approval**: The LLM never accesses the database directly. Registered `IAssistantTool` implementations execute inside the caller's `SecurityContext`, and AI-generated Purchase/Sales Order proposals require explicit human review and approval before creating real orders.

---

## Getting Started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (plus **.NET 9+ SDK** if building `InventoryManagementSystem.slnx` directly, or target `InventoryManagementSystem.API/InventoryManagementSystem.API.csproj`)
- [Node.js 20+](https://nodejs.org/)
- [Microsoft SQL Server](https://www.microsoft.com/en-us/sql-server) (local instance, LocalDB, or Docker)

### 1. Clone the Repository

```bash
git clone https://github.com/AnasAburshaid/Stockly.git
cd Stockly
```

### 2. Configure Backend Secrets & Database Connection

On startup, `InventoryManagementSystem.API` reads `ConnectionStrings:DefaultConnection`, `Jwt:SigningKey`, and `InitialAdmin` seed settings. Configure them using `dotnet user-secrets` for local development:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;TrustServerCertificate=True;" --project InventoryManagementSystem.API
dotnet user-secrets set "Jwt:SigningKey" "<replace-with-a-strong-32-plus-character-secret>" --project InventoryManagementSystem.API
dotnet user-secrets set "InitialAdmin:Email" "admin@example.com" --project InventoryManagementSystem.API
dotnet user-secrets set "InitialAdmin:Password" "<replace-with-strong-password>" --project InventoryManagementSystem.API
dotnet user-secrets set "InitialAdmin:FullName" "System Administrator" --project InventoryManagementSystem.API
```

*(Optional — required only for the AI Assistant)* Configure an [OpenRouter](https://openrouter.ai/) API key via `OPENROUTER_API_KEY` environment variable, `OpenRouter:ApiKey` user-secret, or a git-ignored `.env` file:

```env
OPENROUTER_API_KEY=your_openrouter_api_key_here
```

### 3. Initialize the Database

`InventoryManagementSystem.DataAccess` includes EF Core migrations in `Persistence/Migrations` and `Identity/Migrations`, and `Database/init_azure_sql_schema.sql` provides the baseline SQL schema. Apply migrations with EF Core tools (listed in `dotnet-tools.json`):

```bash
dotnet tool restore
dotnet ef database update --context InventoryDbContext --project InventoryManagementSystem.DataAccess --startup-project InventoryManagementSystem.API
dotnet ef database update --context ApplicationIdentityDbContext --project InventoryManagementSystem.DataAccess --startup-project InventoryManagementSystem.API
```

In `Development`, `IdentitySeeder` automatically provisions the configured `InitialAdmin` user on startup. You can also seed development test users with:

```bash
dotnet run --project InventoryManagementSystem.API -- --seed-development-users
```

### 4. Start the Backend API

```bash
dotnet run --project InventoryManagementSystem.API --launch-profile http
```

- API base URL: `http://localhost:5068` (HTTPS profile: `https://localhost:7133`)
- Health check: `http://localhost:5068/health`
- Swagger UI (Development): `http://localhost:5068/swagger`

### 5. Start the Frontend

```bash
npm --prefix inventory-frontend install
npm --prefix inventory-frontend run dev
```

- Frontend URL: `http://localhost:5173`
- By default, `inventory-frontend/src/services/api.js` targets `http://localhost:5068/api`. Override via `VITE_API_BASE_URL` in `inventory-frontend/.env.development.local` if needed.

---

## Project Structure

```text
Stockly/
├── .github/workflows/                          # CI verification, Backend CD (GHCR + Azure), Frontend SWA CD
├── Database/
│   └── init_azure_sql_schema.sql               # Baseline SQL schema script
├── Screenshots/                                # Application preview screenshots
├── InventoryManagementSystem.slnx              # .NET solution file
├── Dockerfile                                  # Multi-stage .NET 8 non-root API container
├── dotnet-tools.json                           # Local dotnet-ef manifest
├── InventoryManagementSystem.API/              # ASP.NET Core Web API host
│   ├── Authorization/                          # WarehouseRoleHandler & authorization policies
│   ├── Controllers/                            # 27 REST & SSE controllers
│   ├── Development/                            # Local development user seeding CLI
│   └── Program.cs                              # DI, JWT, CORS, Swagger, HealthChecks, Identity seeding
├── InventoryManagementSystem.Business/         # Domain services & application workflows
│   ├── Assistant/                              # OpenRouter client, 11 AI tools, SecurityContext
│   ├── Forecasting/                            # Demand forecasting engine & service
│   ├── PurchaseOrders/                         # PO lifecycle, Goods Receipts & AI proposal planner
│   ├── SalesOrders/                            # SO lifecycle, fulfillment idempotency & direct POS sync
│   ├── StockCounting/                          # Physical stock count sessions & reconciliation
│   ├── StockMovements/                         # Ledger queries, transfers & sp_getapplock writes
│   └── ...                                     # Analytics, AuditLogs, Auth, Replenishment, Suppliers, Warehouses
├── InventoryManagementSystem.DataAccess/       # Persistence layer
│   ├── Entities/                               # EF Core domain entities
│   ├── Enums/                                  # Movement, count, and role enums
│   ├── Identity/                               # ApplicationUser, IdentitySeeder & Identity migrations
│   └── Persistence/                            # InventoryDbContext & Persistence migrations
├── InventoryManagementSystem/                  # xUnit integration & concurrency test project
└── inventory-frontend/                         # React 19 + Vite 8 + Tailwind CSS 4 SPA
    └── src/
        ├── components/                         # Layout (Sidebar), orders workbench, assistant UI
        ├── context/                            # Auth, Theme, and warehouse permissions
        ├── pages/                              # Dashboard, Operations, Catalog, Admin & Assistant pages
        ├── services/                           # Axios API clients & JWT interceptors
        └── utils/                              # Idempotency, formatting & date helpers
```

---

## API Documentation

When running in `Development`, interactive OpenAPI documentation with Bearer JWT support is available at `http://localhost:5068/swagger`.

Representative routes by business area:

| Area | Representative Routes |
|---|---|
| **Health & Auth** | `GET /health`, `POST /api/auth/login`, `GET /api/profile` |
| **Warehouses & Access** | `GET /api/warehouses`, `GET /api/warehouses/{id}/eligible-products`, `POST /api/warehouse-assignments` |
| **Stock Ledger & Counts** | `GET /api/warehouses/{warehouseId}/stock-movements`, `POST /api/warehouses/{warehouseId}/stock-movements/transfers`, `POST /api/warehouses/{warehouseId}/stock-counts` |
| **Purchase Orders & Receipts** | `GET /api/purchase-orders`, `POST /api/purchase-orders`, `GET /api/purchase-orders/{id}/receipts`, `POST /api/purchase-orders/{id}/receive` |
| **Sales Orders** | `GET /api/sales-orders`, `POST /api/sales-orders`, `POST /api/sales-orders/{id}/confirm`, `POST /api/sales-orders/{id}/fulfill` |
| **Forecasting & Replenishment** | `GET /api/forecasting/...`, `GET /api/warehouses/{warehouseId}/replenishment` |
| **AI Assistant & Proposals** | `POST /api/assistant/chat`, `POST /api/assistant/chat-stream`, `POST /api/warehouses/{warehouseId}/purchase-order-proposals/{proposalId}/approve` |
| **Audit & Analytics** | `GET /api/audit-logs`, `GET /api/analytics/...` |

---

## Security & Engineering Practices

- **Authentication & Authorization**: JWT Bearer authentication with server-side warehouse-role policies (`WarehouseRoleHandler`). Authorization is evaluated against the route/resource warehouse ID rather than client-supplied request fields.
- **Database Transactions & Concurrency**: Multi-step stock operations (`StockMovementService`, `SalesOrderService`, `StockCountService`, `PurchaseOrderService`) run inside explicit transactions protected by SQL Server `sp_getapplock`.
- **DTO Boundaries**: Controllers accept and return dedicated request/response DTOs rather than exposing EF Core entities directly.
- **Auditability**: Changes to orders, stock movements, counts, and administrative records are persisted to `AuditLog`.
- **Container & Secret Hygiene**: The API Docker image runs as a non-root user (`USER $APP_UID`), and database connection strings, JWT signing keys, admin seed credentials, and OpenRouter keys are loaded from `dotnet user-secrets`, environment variables, Azure secrets, or git-ignored `.env` files.

*Note: This project has not undergone a formal third-party security audit or penetration test.*

---

## Testing

The backend test suite lives in `InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj` and uses **xUnit**, `WebApplicationFactory`, EF Core InMemory (for CI-safe/isolated tests), and **SQL Server** (for transaction, rollback, and `sp_getapplock` concurrency tests).

```bash
# Run CI-safe backend tests (excludes tests requiring a local SQL Server instance)
dotnet test InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj --filter "FullyQualifiedName!~StockConcurrencyIntegrationTests&FullyQualifiedName!~StockTransferTransactionIntegrationTests&FullyQualifiedName!~AgentProposalSqlTests&FullyQualifiedName!~PersistsCleanlyAgainstRealSqlServerConstraints&FullyQualifiedName!~OnRealSqlServer&FullyQualifiedName!~EmptySqlServerDatabase"

# Run full backend suite (requires local SQL Server)
dotnet test InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj

# Run frontend unit/smoke checks, lint, and production build
npm --prefix inventory-frontend run lint
npm --prefix inventory-frontend run build
node --test inventory-frontend/src/utils/idempotencyUtils.test.js inventory-frontend/src/context/warehousePermissions.test.js inventory-frontend/src/routes.smoke.test.js
```

Test suites cover authentication and profile management, warehouse & admin authorization, order lifecycles (`OrderWorkflowIntegrationTests`, `SalesOrderLifecycleTests`, `DirectSaleOrderSyncTests`), SQL Server concurrency (`StockConcurrencyIntegrationTests`, `SupplierStockConcurrencyIntegrationTests`), stock transfers & counts, forecasting, replenishment, AI assistant/proposal contracts, and frontend route permissions, idempotency helpers, and smoke tests.

---

## Deployment

Stockly is configured for automated CI/CD via GitHub Actions:

- **CI Verification (`.github/workflows/ci-verify.yml`)**: Runs on pushes and pull requests to `main`; builds `InventoryManagementSystem.slnx` in Release mode, executes CI-safe backend integration tests, builds the `Dockerfile` and verifies its non-root user, and builds/smoke-tests the React frontend (`dist/staticwebapp.config.json`).
- **Backend CD (`.github/workflows/backend-cd.yml`)**: On backend changes to `main`, runs backend tests, builds and pushes a SHA-tagged Docker image to **GitHub Container Registry** (`ghcr.io/anasaburshaid/inventory-api`), authenticates to Azure via **OIDC (`azure/login@v2`)**, updates **Azure Container App** `ca-inventory-api` (resource group `rg-inventory-demo`), and polls `/health` until HTTP `200`.
- **Frontend CD (`.github/workflows/azure-static-web-apps-lively-rock-0fea8bc10.yml`)**: Builds `./inventory-frontend` with `VITE_API_BASE_URL` pointing to `ca-inventory-api` and deploys to **Azure Static Web Apps**.
- **Database**: Hosted on **Azure SQL Database** (`InventoryManagementDb`), managed via EF Core migrations and `Database/init_azure_sql_schema.sql`.

---

## Roadmap

Potential future enhancements:

- **Docker Compose Local Stack**: Add a root `docker-compose.yml` for one-command local startup of SQL Server, the .NET 8 API, and the React frontend.
- **Expanded Frontend Component Testing**: Add React Testing Library / end-to-end browser coverage for the Order Creation Workbench and lifecycle modals alongside the existing `node:test` suite.
- **Automated Azure SQL Migration Step in CD**: Optionally run idempotent EF Core migration bundles as a gated step in `backend-cd.yml` before container rollout.

---

## License

This repository does **not currently declare an open-source license** (no `LICENSE` file is present). Unless a license is added by the repository owner, all rights remain reserved.
