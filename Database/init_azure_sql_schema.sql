-- Auto-generated from ApplicationIdentityDbContext + InventoryDbContext EF Core models
-- One-time initialization script for an empty SQL Server / Azure SQL Database

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ==========================================
-- 1. ASP.NET Core Identity Schema
-- ==========================================
CREATE TABLE [AspNetRoles] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AspNetUsers] (
    [Id] nvarchar(450) NOT NULL,
    [FullName] nvarchar(150) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [Email] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AspNetRoleClaims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] nvarchar(450) NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserClaims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserLogins] (
    [LoginProvider] nvarchar(450) NOT NULL,
    [ProviderKey] nvarchar(450) NOT NULL,
    [ProviderDisplayName] nvarchar(max) NULL,
    [UserId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserRoles] (
    [UserId] nvarchar(450) NOT NULL,
    [RoleId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserTokens] (
    [UserId] nvarchar(450) NOT NULL,
    [LoginProvider] nvarchar(450) NOT NULL,
    [Name] nvarchar(450) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
GO


CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
GO


CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
GO


CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
GO


CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
GO


CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
GO


CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
GO



GO

-- ==========================================
-- 2. Inventory & Warehouse Domain Schema
-- ==========================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE TABLE [AdjustmentReason] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(300) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_AdjustmentReason] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Brand] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(100) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_Brand] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Category] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(100) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_Category] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Customer] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(150) NOT NULL,
    [Phone] varchar(30) NULL,
    [Email] varchar(254) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_Customer] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [PurchaseOrderProposalOutcome] (
    [Id] uniqueidentifier NOT NULL,
    [Revision] int NOT NULL,
    [Cancelled] bit NOT NULL,
    [PurchaseOrderId] uniqueidentifier NULL,
    [EditFingerprint] varchar(64) NULL,
    [RevisionToken] nvarchar(max) NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PurchaseOrderProposalOutcome] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Supplier] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(150) NOT NULL,
    [Phone] varchar(30) NULL,
    [Email] varchar(254) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CanSupplyAllCategories] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CanSupplyAllBrands] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_Supplier] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [UnitOfMeasure] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(100) NOT NULL,
    [Code] varchar(20) NOT NULL,
    [Description] nvarchar(250) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_UnitOfMeasure] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Warehouse] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [Name] nvarchar(100) NOT NULL,
    [Code] varchar(20) NOT NULL,
    [Address] nvarchar(250) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CanAcceptAllCategories] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_Warehouse] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [SupplierBrandCapability] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SupplierId] uniqueidentifier NOT NULL,
    [BrandId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_SupplierBrandCapability] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierBrandCapability_Brand] FOREIGN KEY ([BrandId]) REFERENCES [Brand] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SupplierBrandCapability_Supplier] FOREIGN KEY ([SupplierId]) REFERENCES [Supplier] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [SupplierCategoryCapability] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SupplierId] uniqueidentifier NOT NULL,
    [CategoryId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_SupplierCategoryCapability] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierCategoryCapability_Category] FOREIGN KEY ([CategoryId]) REFERENCES [Category] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SupplierCategoryCapability_Supplier] FOREIGN KEY ([SupplierId]) REFERENCES [Supplier] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Product] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SKU] varchar(50) NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [UnitOfMeasureId] uniqueidentifier NOT NULL,
    [ReorderThreshold] int NOT NULL,
    [CategoryId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [SellingPrice] decimal(18,2) NOT NULL,
    [DefaultSellingPrice] decimal(18,2) NULL,
    [BrandId] uniqueidentifier NULL,
    CONSTRAINT [PK_Product] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Product_Brand] FOREIGN KEY ([BrandId]) REFERENCES [Brand] ([Id]),
    CONSTRAINT [FK_Product_Category] FOREIGN KEY ([CategoryId]) REFERENCES [Category] ([Id]),
    CONSTRAINT [FK_Product_UnitOfMeasure] FOREIGN KEY ([UnitOfMeasureId]) REFERENCES [UnitOfMeasure] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [AuditLog] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [UserId] nvarchar(max) NOT NULL,
    [UserName] nvarchar(max) NULL,
    [UserRole] nvarchar(max) NULL,
    [Action] nvarchar(100) NOT NULL,
    [EntityName] nvarchar(100) NOT NULL,
    [EntityId] nvarchar(100) NULL,
    [WarehouseId] uniqueidentifier NULL,
    [Details] nvarchar(max) NULL,
    [IpAddress] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_AuditLog] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditLog_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE SET NULL
);
GO


CREATE TABLE [PurchaseOrder] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [PurchaseOrderNumber] nvarchar(30) NOT NULL,
    [SupplierId] uniqueidentifier NOT NULL,
    [WarehouseId] uniqueidentifier NOT NULL,
    [OrderDate] datetime2 NOT NULL,
    [ExpectedDeliveryDate] datetime2 NULL,
    [Status] nvarchar(30) NOT NULL DEFAULT N'Draft',
    [Notes] nvarchar(1000) NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_PurchaseOrder] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PurchaseOrder_Supplier] FOREIGN KEY ([SupplierId]) REFERENCES [Supplier] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseOrder_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [SalesOrder] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SalesOrderNumber] nvarchar(30) NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [WarehouseId] uniqueidentifier NOT NULL,
    [OrderDate] datetime2 NOT NULL,
    [Status] nvarchar(30) NOT NULL DEFAULT N'Draft',
    [Notes] nvarchar(1000) NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_SalesOrder] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesOrder_Customer] FOREIGN KEY ([CustomerId]) REFERENCES [Customer] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesOrder_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [StockCountSession] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SessionNumber] nvarchar(max) NOT NULL,
    [WarehouseId] uniqueidentifier NOT NULL,
    [Status] varchar(30) NOT NULL,
    [CountType] varchar(30) NOT NULL,
    [Notes] nvarchar(max) NULL,
    [CreatedByUserId] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [SubmittedByUserId] nvarchar(max) NULL,
    [SubmittedAt] datetime2 NULL,
    [ReviewedByUserId] nvarchar(max) NULL,
    [ReviewedAt] datetime2 NULL,
    [ReviewNotes] nvarchar(max) NULL,
    CONSTRAINT [PK_StockCountSession] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StockCountSession_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [WarehouseAssignment] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [UserId] nvarchar(450) NOT NULL,
    [WarehouseId] uniqueidentifier NOT NULL,
    [Role] int NOT NULL DEFAULT 0,
    [AssignedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_WarehouseAssignment] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WarehouseAssignment_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id])
);
GO


CREATE TABLE [WarehouseCategoryRestriction] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [WarehouseId] uniqueidentifier NOT NULL,
    [CategoryId] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_WarehouseCategoryRestriction] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WarehouseCategoryRestriction_Category] FOREIGN KEY ([CategoryId]) REFERENCES [Category] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_WarehouseCategoryRestriction_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [StockMovement] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [ProductId] uniqueidentifier NOT NULL,
    [WarehouseId] uniqueidentifier NOT NULL,
    [Quantity] decimal(18,4) NOT NULL,
    [UnitCost] decimal(18,2) NULL,
    [MovementType] nvarchar(max) NOT NULL,
    [AdjustmentReasonId] uniqueidentifier NULL,
    [ReferenceType] nvarchar(50) NULL,
    [ReferenceId] nvarchar(100) NULL,
    [FulfillmentReferenceNumber] nvarchar(100) NULL,
    [LinkedMovementId] uniqueidentifier NULL,
    [CreatedByUserId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_StockMovement] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StockMovement_AdjustmentReason] FOREIGN KEY ([AdjustmentReasonId]) REFERENCES [AdjustmentReason] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StockMovement_LinkedMovement] FOREIGN KEY ([LinkedMovementId]) REFERENCES [StockMovement] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StockMovement_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StockMovement_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [SupplierProduct] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SupplierId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [SupplierProductCode] nvarchar(100) NULL,
    [LastPurchasePrice] decimal(18,2) NULL,
    [LeadTimeDays] int NULL,
    [IsPreferred] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    CONSTRAINT [PK_SupplierProduct] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierProduct_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupplierProduct_Supplier] FOREIGN KEY ([SupplierId]) REFERENCES [Supplier] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [SupplierStockMovement] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SupplierId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [MovementType] varchar(30) NOT NULL,
    [Quantity] decimal(18,3) NOT NULL,
    [UnitCost] decimal(18,2) NULL,
    [ReferenceType] varchar(50) NULL,
    [ReferenceId] nvarchar(100) NULL,
    [Notes] nvarchar(1000) NULL,
    [CreatedByUserId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_SupplierStockMovement] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierStockMovement_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SupplierStockMovement_Supplier] FOREIGN KEY ([SupplierId]) REFERENCES [Supplier] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [WarehouseProductSetting] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [WarehouseId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [ReorderPoint] decimal(18,2) NOT NULL,
    [TargetStockLevel] decimal(18,2) NOT NULL,
    [MinOrderQuantity] decimal(18,2) NOT NULL DEFAULT 1.0,
    [SellingPrice] decimal(18,2) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_WarehouseProductSetting] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WarehouseProductSetting_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_WarehouseProductSetting_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [GoodsReceipt] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [ReceiptNumber] nvarchar(30) NOT NULL,
    [PurchaseOrderId] uniqueidentifier NOT NULL,
    [WarehouseId] uniqueidentifier NOT NULL,
    [ReceiptReferenceNumber] nvarchar(100) NULL,
    [Notes] nvarchar(1000) NULL,
    [ReceivedByUserId] nvarchar(450) NOT NULL,
    [ReceivedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_GoodsReceipt] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GoodsReceipt_PurchaseOrder] FOREIGN KEY ([PurchaseOrderId]) REFERENCES [PurchaseOrder] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GoodsReceipt_Warehouse] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouse] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [PurchaseOrderLine] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [PurchaseOrderId] uniqueidentifier NOT NULL,
    [LineNumber] int NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [QuantityOrdered] decimal(18,3) NOT NULL,
    [QuantityReceived] decimal(18,3) NOT NULL DEFAULT 0.0,
    [UnitCost] decimal(18,2) NOT NULL,
    [ProductNameSnapshot] nvarchar(200) NULL,
    [ProductSkuSnapshot] varchar(50) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_PurchaseOrderLine] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PurchaseOrderLine_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseOrderLine_PurchaseOrder] FOREIGN KEY ([PurchaseOrderId]) REFERENCES [PurchaseOrder] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [SalesOrderLine] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [SalesOrderId] uniqueidentifier NOT NULL,
    [LineNumber] int NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [QuantityOrdered] decimal(18,3) NOT NULL,
    [QuantityFulfilled] decimal(18,3) NOT NULL DEFAULT 0.0,
    [UnitPrice] decimal(18,2) NOT NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_SalesOrderLine] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesOrderLine_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesOrderLine_SalesOrder] FOREIGN KEY ([SalesOrderId]) REFERENCES [SalesOrder] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [StockCountItem] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [StockCountSessionId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [SystemQuantity] decimal(18,2) NOT NULL,
    [CountedQuantity] decimal(18,2) NULL,
    [DiscrepancyQuantity] decimal(18,2) NULL,
    [Notes] nvarchar(max) NULL,
    CONSTRAINT [PK_StockCountItem] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StockCountItem_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_StockCountItem_StockCountSession] FOREIGN KEY ([StockCountSessionId]) REFERENCES [StockCountSession] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [GoodsReceiptLine] (
    [Id] uniqueidentifier NOT NULL DEFAULT ((newid())),
    [GoodsReceiptId] uniqueidentifier NOT NULL,
    [PurchaseOrderLineId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [QuantityReceived] decimal(18,3) NOT NULL,
    [UnitCost] decimal(18,2) NOT NULL,
    [StockMovementId] uniqueidentifier NOT NULL,
    [Notes] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT ((sysutcdatetime())),
    CONSTRAINT [PK_GoodsReceiptLine] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GoodsReceiptLine_GoodsReceipt] FOREIGN KEY ([GoodsReceiptId]) REFERENCES [GoodsReceipt] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_GoodsReceiptLine_Product] FOREIGN KEY ([ProductId]) REFERENCES [Product] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GoodsReceiptLine_PurchaseOrderLine] FOREIGN KEY ([PurchaseOrderLineId]) REFERENCES [PurchaseOrderLine] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_GoodsReceiptLine_StockMovement] FOREIGN KEY ([StockMovementId]) REFERENCES [StockMovement] ([Id]) ON DELETE NO ACTION
);
GO


CREATE UNIQUE INDEX [UQ_AdjustmentReason_Name] ON [AdjustmentReason] ([Name]);
GO


CREATE INDEX [IX_AuditLog_CreatedAt] ON [AuditLog] ([CreatedAt]);
GO


CREATE INDEX [IX_AuditLog_EntityName_CreatedAt] ON [AuditLog] ([EntityName], [CreatedAt]);
GO


CREATE INDEX [IX_AuditLog_WarehouseId_CreatedAt] ON [AuditLog] ([WarehouseId], [CreatedAt]);
GO


CREATE UNIQUE INDEX [UQ_Brand_Name] ON [Brand] ([Name]);
GO


CREATE UNIQUE INDEX [UQ_Category_Name] ON [Category] ([Name]);
GO


CREATE INDEX [IX_GoodsReceipt_PurchaseOrderId] ON [GoodsReceipt] ([PurchaseOrderId]);
GO


CREATE INDEX [IX_GoodsReceipt_ReceivedAt] ON [GoodsReceipt] ([ReceivedAt]);
GO


CREATE INDEX [IX_GoodsReceipt_WarehouseId] ON [GoodsReceipt] ([WarehouseId]);
GO


CREATE UNIQUE INDEX [UQ_GoodsReceipt_ReceiptNumber] ON [GoodsReceipt] ([ReceiptNumber]);
GO


CREATE UNIQUE INDEX [UX_GoodsReceipt_PO_Reference] ON [GoodsReceipt] ([PurchaseOrderId], [ReceiptReferenceNumber]) WHERE [ReceiptReferenceNumber] IS NOT NULL;
GO


CREATE INDEX [IX_GoodsReceiptLine_GoodsReceiptId] ON [GoodsReceiptLine] ([GoodsReceiptId]);
GO


CREATE INDEX [IX_GoodsReceiptLine_ProductId] ON [GoodsReceiptLine] ([ProductId]);
GO


CREATE INDEX [IX_GoodsReceiptLine_PurchaseOrderLineId] ON [GoodsReceiptLine] ([PurchaseOrderLineId]);
GO


CREATE UNIQUE INDEX [UQ_GoodsReceiptLine_StockMovementId] ON [GoodsReceiptLine] ([StockMovementId]);
GO


CREATE INDEX [IX_Product_BrandId] ON [Product] ([BrandId]);
GO


CREATE INDEX [IX_Product_CategoryId] ON [Product] ([CategoryId]);
GO


CREATE INDEX [IX_Product_UnitOfMeasureId] ON [Product] ([UnitOfMeasureId]);
GO


CREATE UNIQUE INDEX [UQ_Product_SKU] ON [Product] ([SKU]);
GO


CREATE INDEX [IX_PurchaseOrder_OrderDate] ON [PurchaseOrder] ([OrderDate]);
GO


CREATE INDEX [IX_PurchaseOrder_Status] ON [PurchaseOrder] ([Status]);
GO


CREATE INDEX [IX_PurchaseOrder_SupplierId] ON [PurchaseOrder] ([SupplierId]);
GO


CREATE INDEX [IX_PurchaseOrder_WarehouseId] ON [PurchaseOrder] ([WarehouseId]);
GO


CREATE INDEX [IX_PurchaseOrder_WarehouseId_OrderDate] ON [PurchaseOrder] ([WarehouseId], [OrderDate]);
GO


CREATE UNIQUE INDEX [UQ_PurchaseOrder_PurchaseOrderNumber] ON [PurchaseOrder] ([PurchaseOrderNumber]);
GO


CREATE INDEX [IX_PurchaseOrderLine_ProductId] ON [PurchaseOrderLine] ([ProductId]);
GO


CREATE INDEX [IX_PurchaseOrderLine_PurchaseOrderId] ON [PurchaseOrderLine] ([PurchaseOrderId]);
GO


CREATE UNIQUE INDEX [UQ_PurchaseOrderLine_PurchaseOrderId_LineNumber] ON [PurchaseOrderLine] ([PurchaseOrderId], [LineNumber]);
GO


CREATE INDEX [IX_SalesOrder_CustomerId] ON [SalesOrder] ([CustomerId]);
GO


CREATE INDEX [IX_SalesOrder_OrderDate] ON [SalesOrder] ([OrderDate]);
GO


CREATE INDEX [IX_SalesOrder_Status] ON [SalesOrder] ([Status]);
GO


CREATE INDEX [IX_SalesOrder_WarehouseId] ON [SalesOrder] ([WarehouseId]);
GO


CREATE INDEX [IX_SalesOrder_WarehouseId_OrderDate] ON [SalesOrder] ([WarehouseId], [OrderDate]);
GO


CREATE UNIQUE INDEX [UQ_SalesOrder_SalesOrderNumber] ON [SalesOrder] ([SalesOrderNumber]);
GO


CREATE INDEX [IX_SalesOrderLine_ProductId] ON [SalesOrderLine] ([ProductId]);
GO


CREATE INDEX [IX_SalesOrderLine_SalesOrderId] ON [SalesOrderLine] ([SalesOrderId]);
GO


CREATE UNIQUE INDEX [UQ_SalesOrderLine_SalesOrderId_LineNumber] ON [SalesOrderLine] ([SalesOrderId], [LineNumber]);
GO


CREATE INDEX [IX_StockCountItem_ProductId] ON [StockCountItem] ([ProductId]);
GO


CREATE INDEX [IX_StockCountItem_StockCountSessionId] ON [StockCountItem] ([StockCountSessionId]);
GO


CREATE INDEX [IX_StockCountSession_Status] ON [StockCountSession] ([Status]);
GO


CREATE INDEX [IX_StockCountSession_WarehouseId_CreatedAt] ON [StockCountSession] ([WarehouseId], [CreatedAt]);
GO


CREATE INDEX [IX_StockMovement_AdjustmentReasonId] ON [StockMovement] ([AdjustmentReasonId]);
GO


CREATE INDEX [IX_StockMovement_LinkedMovementId] ON [StockMovement] ([LinkedMovementId]);
GO


CREATE INDEX [IX_StockMovement_ProductId] ON [StockMovement] ([ProductId]);
GO


CREATE INDEX [IX_StockMovement_WarehouseId_CreatedAt] ON [StockMovement] ([WarehouseId], [CreatedAt]);
GO


CREATE INDEX [IX_StockMovement_WarehouseId_ProductId_Covering] ON [StockMovement] ([WarehouseId], [ProductId]) INCLUDE ([MovementType], [Quantity], [CreatedAt]);
GO


CREATE UNIQUE INDEX [UX_StockMovement_SO_FulfillmentRef] ON [StockMovement] ([ReferenceType], [ReferenceId], [FulfillmentReferenceNumber]) WHERE [FulfillmentReferenceNumber] IS NOT NULL;
GO


CREATE INDEX [IX_SupplierBrandCapability_BrandId] ON [SupplierBrandCapability] ([BrandId]);
GO


CREATE INDEX [IX_SupplierBrandCapability_SupplierId] ON [SupplierBrandCapability] ([SupplierId]);
GO


CREATE UNIQUE INDEX [UQ_SupplierBrandCapability_Supplier_Brand] ON [SupplierBrandCapability] ([SupplierId], [BrandId]);
GO


CREATE INDEX [IX_SupplierCategoryCapability_CategoryId] ON [SupplierCategoryCapability] ([CategoryId]);
GO


CREATE INDEX [IX_SupplierCategoryCapability_SupplierId] ON [SupplierCategoryCapability] ([SupplierId]);
GO


CREATE UNIQUE INDEX [UQ_SupplierCategoryCapability_Supplier_Category] ON [SupplierCategoryCapability] ([SupplierId], [CategoryId]);
GO


CREATE INDEX [IX_SupplierProduct_ProductId] ON [SupplierProduct] ([ProductId]);
GO


CREATE INDEX [IX_SupplierProduct_SupplierId] ON [SupplierProduct] ([SupplierId]);
GO


CREATE UNIQUE INDEX [UQ_SupplierProduct_Supplier_Product] ON [SupplierProduct] ([SupplierId], [ProductId]);
GO


CREATE UNIQUE INDEX [UQ_SupplierProduct_Supplier_SupplierProductCode] ON [SupplierProduct] ([SupplierId], [SupplierProductCode]) WHERE ([SupplierProductCode] IS NOT NULL);
GO


CREATE UNIQUE INDEX [UX_SupplierProduct_SinglePreferredPerProduct] ON [SupplierProduct] ([ProductId]) WHERE ([IsPreferred]=(1) AND [IsActive]=(1));
GO


CREATE INDEX [IX_SupplierStockMovement_CreatedAt] ON [SupplierStockMovement] ([CreatedAt]);
GO


CREATE INDEX [IX_SupplierStockMovement_ProductId] ON [SupplierStockMovement] ([ProductId]);
GO


CREATE INDEX [IX_SupplierStockMovement_Supplier_Product] ON [SupplierStockMovement] ([SupplierId], [ProductId]);
GO


CREATE UNIQUE INDEX [UX_SupplierStockMovement_Idempotency] ON [SupplierStockMovement] ([ReferenceType], [ReferenceId]) WHERE ([ReferenceType] IS NOT NULL AND [ReferenceId] IS NOT NULL);
GO


CREATE UNIQUE INDEX [UQ_UnitOfMeasure_Code] ON [UnitOfMeasure] ([Code]);
GO


CREATE UNIQUE INDEX [UQ_UnitOfMeasure_Name] ON [UnitOfMeasure] ([Name]);
GO


CREATE UNIQUE INDEX [UQ_Warehouse_Code] ON [Warehouse] ([Code]);
GO


CREATE INDEX [IX_WarehouseAssignment_WarehouseId] ON [WarehouseAssignment] ([WarehouseId]);
GO


CREATE UNIQUE INDEX [UQ_WarehouseAssignment_User_Warehouse] ON [WarehouseAssignment] ([UserId], [WarehouseId]);
GO


CREATE INDEX [IX_WarehouseCategoryRestriction_CategoryId] ON [WarehouseCategoryRestriction] ([CategoryId]);
GO


CREATE INDEX [IX_WarehouseCategoryRestriction_WarehouseId] ON [WarehouseCategoryRestriction] ([WarehouseId]);
GO


CREATE UNIQUE INDEX [UQ_WarehouseCategoryRestriction_Warehouse_Category] ON [WarehouseCategoryRestriction] ([WarehouseId], [CategoryId]);
GO


CREATE INDEX [IX_WarehouseProductSetting_ProductId] ON [WarehouseProductSetting] ([ProductId]);
GO


CREATE UNIQUE INDEX [UX_WarehouseProductSetting_Warehouse_Product] ON [WarehouseProductSetting] ([WarehouseId], [ProductId]);
GO



GO
