# Stockly — Business Domain Correction & System Design Refactoring Plan

## Role & Responsibilities

Act as a Senior Software Architect, Domain-Driven Design (DDD) specialist, and Backend Engineering Lead.

Your task is to deeply inspect the existing Stockly codebase, understand its current architecture and business workflows, identify domain modeling inconsistencies, and design a technically sound refactoring plan.

You must think from a real-world business and enterprise system design perspective.

Do not blindly follow the existing implementation. The current code may contain incorrect business assumptions that need to be challenged.

Your objective is to make Stockly a logically consistent, maintainable, and extensible Multi-Warehouse Inventory & Business Operations Management System.

---

# 1. Project Context

Stockly is an inventory and business operations management platform built for companies that manage physical products across multiple warehouses.

A typical customer organization might be:

- A wholesale distributor.
- A retail business.
- A trading company.
- A company operating multiple warehouses.
- A business purchasing products from external suppliers and selling them to customers.

The platform manages the company's internal operations.

**Stockly is NOT intended to be a supplier marketplace, supplier inventory marketplace, or a platform where external suppliers necessarily have accounts.**

Each organization uses Stockly to manage its own business data and operations.

The supplier and customer are external business entities that interact with the organization. They are not necessarily Stockly users.

---

# 2. Core Business Domain & Ownership Model

The most important architectural principle is data ownership.

The system must clearly distinguish between:

1. The organization's own inventory.
2. External suppliers and their commercial relationships with the organization.
3. External customers and their commercial relationships with the organization.

## Organization

The Organization represents the business subscribing to Stockly.

It owns and manages:

- Warehouses.
- Products.
- Categories.
- Brands.
- Suppliers.
- Customers.
- Purchase Orders.
- Sales Orders.
- Inventory Transactions.
- Stock balances.
- Business operations and financial records.

All organization-owned business data must be properly isolated within its organizational boundary.

Review the existing implementation and determine whether organization-level data isolation is consistently enforced.

Do not assume the existing implementation is correct.

## Warehouses

A company can operate multiple warehouses.

Each warehouse belongs to an organization.

Warehouses contain the organization's physical inventory.

Stock quantities must be tracked per warehouse, product, and any other dimensions supported by the current domain model.

Stockly must never confuse warehouse inventory belonging to the organization with stock physically owned by an external supplier.

## Products

Products represent the items the organization manages, purchases, stores, and sells.

A product belongs to the organization's product catalog.

Product information may include:

- Name.
- SKU.
- Description.
- Category.
- Brand.
- Unit of Measurement.
- Other existing product attributes.

A product existing in the organization's catalog does not automatically mean that the organization currently owns any quantity of it.

Inventory ownership and product catalog membership are separate concepts.

---

# 3. Supplier Domain — Required Business Correction

## Business Definition

A Supplier is an external business entity from which the organization purchases products.

The supplier is NOT an internal warehouse and does NOT automatically have an inventory account inside the organization's Stockly instance.

The organization maintains supplier information for procurement and business relationship management.

Supplier information may include:

- Supplier Name.
- Contact Person.
- Phone Number.
- Email.
- Address.
- Payment Terms.
- Categories supplied.
- Brands supplied.
- Other relevant commercial information.

Preserve useful existing functionality wherever it makes business sense.

## Critical Supplier Inventory Correction

The current implementation appears to allow the organization to:

- Define categories and brands associated with a supplier.
- Add stock quantities to a supplier.
- Associate external resource costs with those quantities.
- Make those quantities available for warehouse purchasing.

This behavior introduces an incorrect or potentially misleading business concept.

The organization generally cannot know a supplier's actual available inventory unless the supplier explicitly provides that information through an integration, portal, or another reliable communication mechanism.

Therefore:

**Supplier stock must NOT be treated as inventory owned or controlled by the organization.**

The refactored system must not assume that supplier inventory is automatically available or synchronized.

Review all existing supplier-related inventory functionality and identify:

- Entities and database tables representing supplier stock.
- Supplier stock creation and update operations.
- External resource purchasing logic.
- Supplier product quantity management.
- Any purchasing workflows that depend on supplier stock.
- API endpoints, DTOs, commands, queries, services, and UI components involved.

Determine which components should be removed, redesigned, or retained under a more appropriate business concept.

## Supplier Product Relationship

If the business requires supplier-specific product information, consider introducing or retaining a SupplierProduct or SupplierOffering concept.

This relationship may represent:

- Which products a supplier can supply.
- Supplier-specific product references.
- Agreed purchasing prices.
- Historical purchasing prices.
- Minimum order quantities.
- Lead times.
- Other relevant procurement information.

Important distinctions:

- SupplierProduct is not supplier-owned inventory.
- A supplier offering a product does not guarantee its current availability.
- Supplier-specific pricing is commercial information, not inventory valuation.
- Actual purchase prices should also be recorded on the relevant purchase order lines.

Do not introduce unnecessary entities. First inspect the current domain model and determine whether a separate SupplierProduct entity is justified.

---

# 4. Procurement & Purchase Order Workflow

Purchasing must represent a real business transaction between the organization and an external supplier.

The intended workflow is:

1. An authorized organization user selects an existing supplier.
2. The user creates a Purchase Order.
3. The user selects products from the organization's product catalog.
4. The user specifies quantities and agreed unit prices.
5. The system records the purchase order and its line items.
6. The order progresses through the appropriate lifecycle states supported by the business.
7. When goods physically arrive, an authorized user records a Goods Receipt.
8. The received quantities are validated against the purchase order and receiving rules.
9. The system records inventory transactions for the accepted quantities.
10. The organization's warehouse inventory is updated through the existing inventory ledger mechanism.

The system must distinguish between:

- Draft purchase orders.
- Submitted or approved purchase orders.
- Ordered quantities.
- Received quantities.
- Remaining quantities.
- Cancelled quantities.
- Partially received orders.
- Fully received orders.

Review the existing purchase order lifecycle before proposing changes.

Do not assume that creating a Purchase Order increases inventory.

**Inventory must only increase when goods are actually received and the corresponding inventory transaction is recorded.**

The purchase order must preserve the agreed product description, quantity, and unit price at the time of the transaction, even if the product catalog or supplier pricing changes later.

Also evaluate:

- Partial receipts.
- Over-receiving restrictions.
- Duplicate receipt prevention.
- Purchase order cancellation.
- Receipt history.
- Supplier invoice references, if supported.

---

# 5. Customer Domain — Preserve the Correct Business Concept

Customers are external entities that purchase products from the organization.

They are conceptually different from suppliers, but both are external business counterparties.

A Customer should remain an organization-owned business record.

Customer information may include:

- Customer Name.
- Contact Person.
- Phone Number.
- Email.
- Address.
- Payment Terms.
- Other existing customer information.

Customers do not need Stockly accounts or access to the organization's inventory unless a separate customer portal is intentionally introduced in the future.

## Sales Workflow

The intended workflow is:

1. An authorized user selects a customer.
2. The user creates a Sales Order.
3. The user selects products from the organization's product catalog.
4. The user specifies quantities and selling prices.
5. The system validates available company inventory.
6. The order progresses through its business lifecycle.
7. When products are dispatched, the system records the corresponding inventory transactions.
8. The organization's inventory decreases according to the actual dispatched quantities.

Review the existing implementation to determine whether the current sales workflow follows these principles.

Do not assume that creating a Sales Order automatically means goods have been dispatched.

Preserve existing customer-related functionality unless a specific business inconsistency is identified.

---

# 6. Inventory Ledger & Stock Ownership

Stockly currently uses an inventory ledger approach rather than relying on freely mutable stock quantities.

This is an important architectural principle that must be preserved.

The inventory ledger must represent actual inventory movements belonging to the organization.

Examples include:

- Purchase Receipt: Inventory In.
- Sales Dispatch: Inventory Out.
- Warehouse Transfer: Inventory Out from source and Inventory In to destination.
- Customer Return: Inventory In, subject to return rules.
- Supplier Return: Inventory Out.
- Stock Adjustment: Inventory correction with appropriate authorization and reason.

Review the current ledger implementation.

Ensure that:

- External supplier stock is not mixed with organizational inventory.
- Inventory movements are traceable.
- Transactions cannot accidentally be duplicated.
- Historical inventory records remain consistent.
- Warehouse-level balances are derived from the appropriate inventory transactions or the existing validated balance mechanism.

Do not introduce a second inventory tracking mechanism if the existing ledger already provides the required functionality.

---

# 7. External Resource Concept

The current system contains functionality involving external resources and costs associated with supplier stock.

Investigate what this concept represents in the existing codebase.

Determine whether these records actually represent:

- Supplier purchasing costs.
- Procurement expenses.
- Product acquisition costs.
- External resource consumption.
- Another existing business concept.

Do not simply delete the functionality without understanding its original purpose.

If the concept represents acquisition cost, determine how it should be represented in the procurement and inventory valuation domains.

Ensure that the organization does not incorrectly treat a supplier's external purchasing costs as its own inventory.

---

# 8. Multi-Tenancy & Data Isolation

Stockly is intended to serve multiple independent organizations.

Review how the existing system separates organizational data.

Pay particular attention to:

- Organization ownership.
- Warehouse ownership.
- Supplier ownership.
- Customer ownership.
- Product ownership.
- Purchase order ownership.
- Sales order ownership.
- Inventory transaction ownership.

An organization must never access another organization's business records.

Suppliers and customers may independently work with multiple organizations, but their records and relationships must remain isolated unless an explicitly designed shared-entity architecture exists.

Do not assume that sharing the same supplier name means two organizations should share the same supplier record.

Evaluate authorization and ownership validation at the application and data access layers.

---

# 9. Technical Architecture Constraints

Inspect the actual repository before proposing implementation changes.

Preserve the existing architectural style and technology stack wherever possible.

Do not introduce unnecessary architectural patterns or dependencies.

The refactoring must respect:

- Existing Clean Architecture boundaries.
- Domain responsibilities.
- Application services and use cases.
- Repository and data access responsibilities.
- DTO and API contracts.
- Existing validation mechanisms.
- Existing authentication and authorization.
- Existing inventory ledger design.
- Existing EF Core configurations and migrations.
- Existing background jobs and integrations.

Pay attention to transactional consistency.

For example, receiving a purchase order and creating the associated inventory transactions must not leave the system in a partially completed state.

Evaluate database constraints, concurrency, idempotency, and transactional boundaries wherever relevant.

Avoid breaking existing frontend contracts without identifying the required corresponding changes.

---

# 10. Backward Compatibility & Existing Data

Stockly is already implemented, deployed, and contains seeded or test business data.

This is a refactoring of an existing application, NOT a greenfield development project.

Before proposing destructive database changes:

- Inspect existing entities and relationships.
- Inspect existing migrations.
- Identify existing records that would be affected.
- Determine whether supplier stock records can be migrated into procurement records.
- Determine whether any historical inventory records depend on the existing supplier stock model.
- Preserve valid historical business transactions.
- Avoid unnecessary data loss.

Any database migration must have a clear migration and rollback strategy.

Do not propose deleting production data as a shortcut.

If the correct migration path is uncertain, document the uncertainty and propose an investigation step.

---

# 11. Your Task — Analysis & Planning ONLY

At this stage, DO NOT MODIFY APPLICATION SOURCE CODE.

Do not implement the refactoring.

Do not generate database migrations.

Do not modify frontend components.

Do not delete existing entities or files.

Your responsibility is to produce a comprehensive, evidence-based implementation plan.

First, inspect the repository thoroughly.

Investigate at minimum:

- Domain entities.
- Entity relationships.
- EF Core configurations.
- Database migrations.
- Repositories.
- Application services.
- Commands and queries.
- DTOs.
- Validators.
- Controllers and API endpoints.
- Authentication and authorization.
- Frontend supplier workflows.
- Frontend purchase workflows.
- Frontend customer workflows.
- Frontend inventory workflows.
- Relevant tests.

Trace the existing business workflows end-to-end rather than inspecting files in isolation.

When identifying an issue, reference the actual file paths and relevant classes or methods.

Clearly distinguish:

1. Confirmed implementation problems.
2. Potential design problems requiring further investigation.
3. Existing functionality that is already correct.
4. Recommended architectural improvements.

Do not invent implementation details or assume a feature exists without finding evidence.

---

# 12. Required Deliverable: plan.md

Create a detailed file named:

`plan.md`

Place it at the repository root.

The document must be an actionable technical implementation plan.

It must contain the following sections:

## A. Executive Summary
Explain the business problem, the incorrect assumptions in the existing design, and the intended target system.

## B. Existing System Analysis
Document the current implementation.

Include:
- Relevant entities.
- Database relationships.
- Current supplier workflow.
- Current purchasing workflow.
- Current customer workflow.
- Current inventory workflow.
- Relevant API and frontend components.

Include actual file paths and class names.

## C. Target Business Model
Define the corrected business domain.

Explain the responsibilities and relationships of:

- Organization.
- Warehouse.
- Product.
- Category.
- Brand.
- Supplier.
- SupplierProduct / SupplierOffering, if required.
- Customer.
- PurchaseOrder.
- PurchaseOrderLine.
- GoodsReceipt.
- GoodsReceiptLine, if required.
- SalesOrder.
- SalesOrderLine.
- InventoryTransaction.

Do not force the introduction of every suggested entity. Justify the final model based on the existing implementation.

## D. Target Architecture & Domain Relationships
Include:
- Entity relationship descriptions.
- Ownership boundaries.
- Data flow.
- Supplier and customer relationships.
- Inventory ownership rules.

Provide a Mermaid ER diagram illustrating the proposed domain model.

Also include Mermaid flow diagrams for:

1. Purchase and Goods Receipt.
2. Sales and Goods Dispatch.
3. Warehouse Transfers.

## E. Current vs Target Comparison
Create a table explaining:

- Current behavior.
- Identified problem.
- Proposed behavior.
- Required changes.

## F. Detailed Implementation Phases

Break implementation into small, ordered, independently verifiable phases.

For each phase specify:

- Objective.
- Exact files/classes likely to change.
- Backend changes.
- Database changes.
- Frontend changes.
- API contract changes.
- Validation and business rules.
- Tests required.
- Acceptance criteria.
- Dependencies on previous phases.

Prefer small safe changes over a large rewrite.

## G. Database Migration Strategy
Explain how to transition from the current database model to the corrected model.

Identify:
- Tables and columns affected.
- Data migration requirements.
- Historical record preservation.
- Foreign key changes.
- Migration ordering.
- Rollback considerations.

## H. Testing Strategy
Include:
- Domain/business rule tests.
- Application use case tests.
- Repository and database tests.
- API integration tests.
- Authorization and multi-tenancy tests.
- Inventory ledger consistency tests.
- Frontend workflow tests.
- Regression testing.

## I. Risks & Architectural Decisions
Identify trade-offs, unresolved questions, and potentially destructive changes.

For every major architectural decision, explain WHY it is recommended and WHAT alternative was considered.

## J. Final Implementation Checklist
Provide an ordered checklist that can be followed during implementation.

---

# 13. Planning Quality Requirements

The plan must be specific to the actual Stockly codebase.

Avoid generic recommendations such as "update the supplier module" without specifying what must change and why.

Use concrete class names, file paths, relationships, endpoints, and business scenarios whenever they can be established through repository inspection.

Do not assume that all existing features are wrong.

Preserve correct functionality.

Do not expand scope into unrelated features such as:

- Supplier Marketplace.
- External Supplier Portal.
- Third-party supplier inventory synchronization.
- Customer Portal.
- Unnecessary ERP functionality.

These may be future extensions, but they are not part of this refactoring.

The target should remain a practical, production-oriented multi-warehouse inventory and business operations platform.

---

# 14. Final Instructions

After completing the repository investigation:

1. Create `plan.md` at the repository root.
2. Ensure it contains the complete implementation plan.
3. Verify that every major recommendation is grounded in actual repository evidence.
4. Clearly flag assumptions and unresolved questions.
5. Do not modify application source code or database migrations.
6. Do not start implementation.
7. Report the plan file location and provide a concise summary of the proposed implementation phases.

**The most important requirement: Understand the existing business logic first, then design the corrected system. Do not rush into coding or destructive refactoring.**