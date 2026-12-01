# Inventory & Warehouse Management System

A full-stack **multi-warehouse inventory, procurement, sales, and demand-forecasting platform** built with **ASP.NET Core 8**, **Entity Framework Core**, **SQL Server**, and **React 19**.

Designed around an **append-only stock movement ledger**, **SQL Server transaction-scoped application locks (`sp_getapplock`)**, **warehouse-scoped role-based access control**, and an **AI Procurement & Inventory Assistant** powered by tool-calling over live warehouse data.

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/aspnet/core/)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4)](https://learn.microsoft.com/en-us/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-Database-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/en-us/sql-server)
[![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![Vite](https://img.shields.io/badge/Vite-8-646CFF?logo=vite&logoColor=white)](https://vite.dev/)
[![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-4-06B6D4?logo=tailwindcss&logoColor=white)](https://tailwindcss.com/)

---

## Table of Contents

- [Key Features](#key-features)
- [Technology Stack](#technology-stack)
- [Architecture & System Design](#architecture--system-design)
- [Screenshots & Application Preview](#screenshots--application-preview)
- [Getting Started](#getting-started)
- [Project Structure](#project-structure)
- [API Documentation](#api-documentation)
- [Security & Engineering Practices](#security--engineering-practices)
- [Testing](#testing)
- [Roadmap](#roadmap)
- [Contributing & License](#contributing--license)

---

## Key Features

### Multi-Warehouse Inventory & Ledger Accounting
- **Append-Only Stock Movement Ledger**: On-hand stock is calculated from immutable `StockMovement` records (`Purchase`, `Sale`, `AdjustmentIn`, `AdjustmentOut`, `TransferIn`, `TransferOut`) rather than mutable balance columns.
- **Inter-Warehouse Transfers**: Atomic source-and-destination stock transfers inside a single database transaction so partial transfers cannot persist on failure.
- **Physical Stock Counts & Reconciliation**: Structured stock counting sessions (`StockCountSession`, `StockCountItem`) with variance tracking and compensating adjustment movements.
- **Warehouse Category Eligibility**: Configure whether a warehouse accepts all categories or only approved product categories (`WarehouseCategoryRestriction`).

### Procurement & Sales Lifecycles
- **Purchase Orders**: Full lifecycle (`Draft -> Ordered -> PartiallyReceived -> Received`) with partial receiving, line-level management on drafts, and supplier-product pricing.
- **Sales Orders & Direct POS Separation**: Full lifecycle (`Draft -> Confirmed/Ordered -> PartiallyFulfilled -> Fulfilled`) with partial dispatch, stock validation at dispatch, and a separate direct POS sale workflow.
- **Interactive Order Creation Workbench**: Split-pane React creation experience for Purchase and Sales Orders featuring searchable supplier/customer selectors, product search by name/SKU/barcode/brand, category and stock filters, live per-warehouse on-hand stock visibility, and insufficient-stock warnings.
- **Supplier Management**: Supplier catalogs (`SupplierProduct`), preferred-supplier flags, lead times, brand/category capabilities, and supplier stock tracking.

### Replenishment, Forecasting & Analytics
- **Demand Forecasting**: Statistical demand forecasting service (`ForecastingController`, `ForecastingService`) using historical movement and sales data to project demand per product and warehouse.
- **Replenishment Planning**: Low-stock detection, warehouse product settings, and reorder recommendations (`ReplenishmentController`).
- **Operational Analytics**: Warehouse stock valuation, order metrics, and movement reporting (`AnalyticsController`).

### AI Capabilities
- **AI Inventory Assistant**: Conversational assistant (`POST /api/assistant/chat` and SSE streaming `POST /api/assistant/chat-stream`) backed by OpenRouter (`nvidia/nemotron-3-ultra-550b-a55b:free` with rate-limit fallback) and 10 server-side tools (`GetProductsTool`, `GetWarehouseInventoryTool`, `GetLowStockAndReplenishmentTool`, `GetStockMovementsTool`, `GetPurchaseOrdersTool`, `GetSalesOrdersTool`, `GetStockCountsTool`, `GetAuditLogsTool`, `GetDemandForecastsTool`, `PreparePurchaseOrderProposalTool`). Every tool executes inside the authenticated user's warehouse-scoped `SecurityContext`.
- **AI Purchase Order Agent**: Analyzes warehouse inventory, identifies zero-stock categories, checks supplier capabilities and pricing, and generates structured, human-reviewable Purchase Order proposals (`PurchaseOrderProposalController` / `PurchaseOrderProposalService`) without auto-committing orders.

### Access Control & Auditability
- **JWT Authentication & Identity**: ASP.NET Core Identity with JWT Bearer tokens and password complexity enforcement.
- **Warehouse-Scoped RBAC**: Global `Admin` role plus warehouse-local roles (`Manager`, `Supervisor`, `Employee`) enforced via `WarehouseAssignment` and ASP.NET Core authorization policies.
- **Audit Trail**: Persistent `AuditLog` records for sensitive actions and order state transitions.

---

## Technology Stack

| Layer | Technologies |
|---|---|
| **Backend API** | C#, .NET 8, ASP.NET Core Web API, Swashbuckle (Swagger/OpenAPI) |
| **Data & Persistence** | Entity Framework Core 8, Microsoft SQL Server, `sp_getapplock` |
| **Auth & Security** | ASP.NET Core Identity, JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`, `System.IdentityModel.Tokens.Jwt`) |
| **AI Integration** | OpenRouter Chat Completions & SSE Streaming (`HttpClient`), Server-Side Tool Registry |
| **Frontend SPA** | React 19, Vite 8, Tailwind CSS 4, React Router 7, Axios, Lucide React |
| **Testing & Tooling** | xUnit, `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`), EF Core InMemory (unit/isolated tests), SQL Server integration tests, ESLint |

---

## Architecture & System Design

The solution follows a layered Clean Architecture structure across three backend projects, an integration test project, and a React SPA:

```mermaid
flowchart TB
    Client["React 19 SPA (Vite + Tailwind CSS)"]
    API["InventoryManagementSystem.API<br/>Controllers, JWT Auth, Warehouse Policies, Swagger"]
    Business["InventoryManagementSystem.Business<br/>Domain Services, Lifecycles, Forecasting, AI Tool Orchestrator"]
    Data["InventoryManagementSystem.DataAccess<br/>EF Core DbContexts, Entities, Identity, SQL Server"]
    DB[("Microsoft SQL Server<br/>StockMovement Ledger + sp_getapplock")]
    LLM["OpenRouter API<br/>Tool-Calling & SSE Streaming"]

    Client -->|"HTTPS / REST + SSE + JWT"| API
    API --> Business
    Business --> Data
    Data --> DB
    Business -->|"Server-Side Tool Loop"| LLM
```

### Layer Responsibilities & Dependency Flow

- **`InventoryManagementSystem.DataAccess` (Domain & Persistence)**: Contains business entities, domain enums (`StockMovementType`, `WarehouseAssignmentRole`, `StockCountStatus`), ASP.NET Core Identity models (`ApplicationUser`, `IdentitySeeder`), and EF Core contexts (`InventoryDbContext`, `ApplicationIdentityDbContext`).
- **`InventoryManagementSystem.Business` (Application & Services)**: Implements business workflows, order lifecycles, stock ledger validation, concurrency locking, demand forecasting, replenishment, and AI assistant tool orchestration. Depends on `DataAccess`, never on `API`.
- **`InventoryManagementSystem.API` (Presentation & Composition)**: Exposes REST endpoints and SSE streaming, configures dependency injection, JWT authentication, warehouse authorization policies (`RequireWarehouseManager`, `RequireWarehouseSupervisor`, `RequireWarehouseEmployee`), CORS, and Swagger.
- **`inventory-frontend` (Client SPA)**: React 19 + Vite application communicating with the API via Axios with JWT interceptors and role/warehouse-aware UI guards.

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
    U->>A: 2. Confirm Order
    A->>S: Transition Draft -> Ordered
    U->>A: 3. Receive (PO) / Dispatch (SO)
    A->>S: Authorize user against WarehouseId
    S->>D: BEGIN TRAN + EXEC sp_getapplock (WarehouseId + ProductId)
    D-->>S: Lock acquired
    S->>D: Compute on-hand stock from StockMovement ledger
    S->>D: Validate remaining qty & non-negative stock
    S->>D: Insert StockMovement + update Order status -> COMMIT
```

### Key Engineering Decisions

1. **Append-Only Movement Ledger vs. Mutable Stock Columns**: Stock levels are computed from `StockMovement` rows rather than updated in place on a product/warehouse balance column. Historical movements are never mutated; corrections are recorded as compensating movements, preserving a complete audit trail.
2. **SQL Server `sp_getapplock` for Concurrency Control**: Outbound stock deductions, sales dispatches, stock count reconciliations, and transfers open an explicit database transaction and acquire a transaction-owned `sp_getapplock` scoped to `(WarehouseId, ProductId)` before reading on-hand stock. This prevents two concurrent requests from reading the same balance and overselling.
3. **Warehouse-Scoped Authorization**: `Admin` is a global role, whereas `Manager`, `Supervisor`, and `Employee` are warehouse-local roles backed by `WarehouseAssignment`. `WarehouseRoleHandler` evaluates permissions against the target warehouse resource rather than trusting client-supplied role or warehouse flags.
4. **Server-Side AI Tool Execution**: The LLM never accesses the database directly. It invokes registered `IAssistantTool` implementations filtered by the caller's `SecurityContext`, and purchase order suggestions are returned as reviewable proposals rather than automatically committed orders.

---

## Screenshots & Application Preview

No screenshot assets are currently committed to the repository. Adding captures of the following views to a `docs/screenshots/` directory is recommended for repository visitors:

- `[Placeholder]` **Dashboard & Multi-Warehouse Overview** — stock health, pending orders, and replenishment alerts.
- `[Placeholder]` **Purchase & Sales Order Creation Workbench** — split-pane catalog search, category pills, and live warehouse stock indicators.
- `[Placeholder]` **Warehouse Stock & Movement Ledger** — movement history, transfers, and stock count reconciliation.
- `[Placeholder]` **AI Inventory Assistant** — natural-language inventory queries and interactive Purchase Order proposals.

---

## Getting Started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/)
- [Microsoft SQL Server](https://www.microsoft.com/en-us/sql-server) (local instance, LocalDB, or Docker)

### 1. Clone the Repository

```bash
git clone <repository-url>
cd InventoryManagementSystem
```

### 2. Configure Backend Secrets & Database Connection

On startup, `InventoryManagementSystem.API` reads the SQL Server connection string (`ConnectionStrings:DefaultConnection`), JWT signing key (`Jwt:SigningKey`), and initial admin seed credentials (`InitialAdmin:Email`, `InitialAdmin:Password`, `InitialAdmin:FullName`).

Configure these using `dotnet user-secrets` (recommended for local development):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=InventoryWarehouseManagementDB;Trusted_Connection=True;TrustServerCertificate=True;" --project InventoryManagementSystem.API
dotnet user-secrets set "Jwt:SigningKey" "<replace-with-a-strong-32-plus-character-secret>" --project InventoryManagementSystem.API
dotnet user-secrets set "InitialAdmin:Email" "admin@example.com" --project InventoryManagementSystem.API
dotnet user-secrets set "InitialAdmin:Password" "StrongPass123!" --project InventoryManagementSystem.API
dotnet user-secrets set "InitialAdmin:FullName" "System Administrator" --project InventoryManagementSystem.API
```

*(Optional — required only for the AI Inventory Assistant)* Configure an [OpenRouter](https://openrouter.ai/) API key via user-secrets, environment variable (`OPENROUTER_API_KEY`), or a git-ignored `.env` file:

```bash
dotnet user-secrets set "OpenRouter:ApiKey" "<your-openrouter-api-key>" --project InventoryManagementSystem.API
```

Example `.env` template (do not commit real keys):

```env
OPENROUTER_API_KEY=your_openrouter_api_key_here
```

### 3. Initialize the Database

`InventoryManagementSystem.DataAccess` does not currently include an EF Core `Migrations/` folder; schema and demo data scripts are located in the repository root and `scripts/` (`seed_demo_data.sql`, `scripts/add_purchase_order_proposal_outcome.sql`, `scripts/seed_demand_forecasting_dev.sql`). Ensure the `InventoryWarehouseManagementDB` database exists and apply the schema/seed scripts appropriate for your environment.

In `Development`, `IdentitySeeder` automatically provisions the configured `InitialAdmin` user on startup. You can also provision development test users via:

```bash
dotnet run --project InventoryManagementSystem.API -- --seed-development-users
```

### 4. Start the Backend API

```bash
dotnet run --project InventoryManagementSystem.API --launch-profile http
```

- API base URL: `http://localhost:5068` (HTTPS launch profile: `https://localhost:7133`)
- Swagger UI (Development): `http://localhost:5068/swagger`

### 5. Start the Frontend

```bash
npm --prefix inventory-frontend install
npm --prefix inventory-frontend run dev
```

- Frontend URL: `http://localhost:5173`
- By default, `inventory-frontend/src/services/api.js` targets `http://localhost:5068/api`. To override it, set `VITE_API_BASE_URL` in `inventory-frontend/.env.development.local`:

```env
VITE_API_BASE_URL=http://localhost:5068/api
```

---

## Project Structure

```text
InventoryManagementSystem/
├── InventoryManagementSystem.slnx              # .NET solution file
├── InventoryManagementSystem.API/              # ASP.NET Core Web API host
│   ├── Authorization/                          # WarehouseRoleHandler & policy requirements
│   ├── Controllers/                            # REST & SSE controllers (26 controllers)
│   ├── Development/                            # Local development user seeding CLI
│   └── Program.cs                              # DI registration, JWT, CORS, Swagger, Identity seeding
├── InventoryManagementSystem.Business/         # Application services & domain workflows
│   ├── Assistant/                              # OpenRouter client, 10 AI tools, security context
│   ├── Forecasting/                            # Demand forecasting engine & service
│   ├── PurchaseOrders/                         # PO lifecycle & AI proposal planner/service
│   ├── SalesOrders/                            # SO lifecycle, dispatch & direct POS sync
│   ├── StockCounting/                          # Physical stock count sessions & reconciliation
│   ├── StockMovements/                         # Ledger queries, transfers & sp_getapplock writes
│   └── ...                                     # Analytics, AuditLogs, Auth, Replenishment, Suppliers, Warehouses
├── InventoryManagementSystem.DataAccess/       # Persistence layer
│   ├── Entities/                               # EF Core domain entities
│   ├── Enums/                                  # Movement, count, and role enums
│   ├── Identity/                               # ApplicationUser & IdentitySeeder
│   └── Persistence/                            # InventoryDbContext
├── InventoryManagementSystem/                  # xUnit test project (IntegrationTests)
├── inventory-frontend/                         # React 19 + Vite + Tailwind CSS SPA
│   └── src/
│       ├── components/orders/                  # OrderCreateWorkbench, PartnerSelector, ProductCatalogPicker
│       ├── pages/                              # Dashboard, POs, SOs, Stock Movements, Assistant, Forecasting, etc.
│       └── services/                           # Axios API clients & auth interceptors
└── scripts/                                    # SQL helper & seed scripts
```

---

## API Documentation

When running in `Development`, interactive OpenAPI documentation with Bearer JWT support is available at:

```text
http://localhost:5068/swagger
```

Representative endpoints by business area:

| Area | Representative Routes |
|---|---|
| **Auth & Profile** | `POST /api/auth/login`, `GET /api/auth/me` |
| **Warehouses & Assignments** | `GET /api/warehouses`, `GET /api/warehouses/{id}/eligible-products`, `POST /api/warehouse-assignments` |
| **Stock Ledger & Counts** | `GET /api/warehouses/{warehouseId}/stock-movements`, `POST /api/warehouses/{warehouseId}/stock-counts` |
| **Purchase Orders** | `GET /api/purchase-orders`, `POST /api/purchase-orders`, `POST /api/purchase-orders/{id}/receive` |
| **Sales Orders** | `GET /api/sales-orders`, `POST /api/sales-orders`, `POST /api/sales-orders/{id}/dispatch` |
| **Forecasting & Replenishment** | `GET /api/forecasting/...`, `GET /api/warehouses/{warehouseId}/replenishment` |
| **AI Assistant & Proposals** | `POST /api/assistant/chat`, `POST /api/assistant/chat-stream`, `POST /api/warehouses/{warehouseId}/purchase-order-proposals/{proposalId}/approve` |
| **Audit & Analytics** | `GET /api/audit-logs`, `GET /api/analytics/...` |

---

## Security & Engineering Practices

- **Authentication & Authorization**: JWT Bearer authentication with server-side warehouse-role policies (`WarehouseRoleHandler`). Authorization is evaluated against the route/resource warehouse ID rather than client-supplied request fields.
- **Database Transactions & Concurrency**: Multi-step stock operations (`StockMovementService`, `SalesOrderService`, `StockCountService`, `PurchaseOrderProposalService`) run inside explicit transactions protected by SQL Server `sp_getapplock`.
- **DTO Boundaries**: Controllers accept and return dedicated request/response DTOs rather than exposing EF Core entities directly.
- **Auditability**: Changes to orders, stock movements, and administrative records are recorded via `AuditLog`.
- **Secret Hygiene**: Database connection strings, JWT signing keys, admin seed credentials, and OpenRouter keys are loaded from `dotnet user-secrets`, environment variables, or git-ignored `.env` files.

*Note: This project has not undergone a formal third-party security audit or penetration test.*

---

## Testing

The test suite lives in `InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj` and uses **xUnit**, `WebApplicationFactory`, EF Core InMemory (for isolated/API tests), and **SQL Server** (for transaction, rollback, and `sp_getapplock` concurrency tests).

```bash
# Run the backend test suite
dotnet test InventoryManagementSystem/InventoryManagementSystem.IntegrationTests.csproj

# Run frontend linting and production build check
npm --prefix inventory-frontend run lint
npm --prefix inventory-frontend run build
```

Test coverage spans authentication/profile, warehouse & company-wide authorization, order lifecycles (`OrderWorkflowIntegrationTests`, `SalesOrderLifecycleTests`, `DirectSaleOrderSyncTests`), SQL Server concurrency (`StockConcurrencyIntegrationTests`, `SupplierStockConcurrencyIntegrationTests`), stock transfers & counts, forecasting, replenishment, and AI assistant/proposal contracts.

---

## Roadmap

Potential future enhancements (not currently implemented):

- **EF Core Migrations Baseline**: Add checked-in EF Core migrations in `InventoryManagementSystem.DataAccess` alongside the existing SQL scripts for automated schema provisioning.
- **Containerized Local Stack**: Add a `Dockerfile` and `docker-compose.yml` for one-command startup of SQL Server, the .NET 8 API, and the React frontend.
- **Automated Frontend Unit/Component Tests**: Add Vitest + React Testing Library coverage for the Order Creation Workbench and lifecycle views.
- **CI Pipeline**: Configure GitHub Actions to run `dotnet test`, `eslint`, and `vite build` on pull requests.

---

## Contributing & License

### Contributing

1. Fork the repository and create a feature branch (`git checkout -b feature/your-feature`).
2. Follow the existing layered boundaries (`API` -> `Business` -> `DataAccess`) and ledger/concurrency rules documented in [InventoryManagementSystem/AGENTS.md](InventoryManagementSystem/AGENTS.md).
3. Run `dotnet test` and frontend `lint`/`build` before opening a pull request.

### License

This repository does **not currently declare an open-source license** (no `LICENSE` file is present). Unless a license is added by the repository owner, all rights remain reserved.
