-- =========================================================================================
-- Stockly Azure SQL Demo Seed Script (Idempotent, Lightweight)
-- Seeds: 5 Units of Measure, 10 Categories, 14 Brands, 3 Warehouses, 5 Suppliers,
--        5 Customers, 4 Adjustment Reasons, 25 Products, and moderate initial stock/orders.
-- =========================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @AdminUserId NVARCHAR(450) = (
    SELECT TOP 1 u.Id
    FROM AspNetUsers u
    JOIN AspNetUserRoles ur ON ur.UserId = u.Id
    JOIN AspNetRoles r ON r.Id = ur.RoleId
    WHERE r.Name = 'Admin'
);
IF @AdminUserId IS NULL
    SET @AdminUserId = (SELECT TOP 1 Id FROM AspNetUsers);
IF @AdminUserId IS NULL
    THROW 50001, 'No user found in AspNetUsers. Start the API once so IdentitySeeder creates the initial Admin user.', 1;

-- 1. UNITS OF MEASURE (matching original local setup)
INSERT INTO [UnitOfMeasure] ([Name], [Code], [Description], [IsActive])
SELECT v.[Name], v.[Code], v.[Description], 1
FROM (VALUES
    (N'Piece',    'pcs',  N'Individual countable unit'),
    (N'Kilogram', 'kg',   N'Weight in kilograms'),
    (N'Box',      'box',  N'Standard boxed unit'),
    (N'Liter',    'L',    N'Liquid volume in liters'),
    (N'Pack',     'pack', N'Multi-item retail pack')
) AS v([Name], [Code], [Description])
WHERE NOT EXISTS (SELECT 1 FROM [UnitOfMeasure] u WHERE u.[Code] = v.[Code] OR u.[Name] = v.[Name]);

DECLARE @UomPcs  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM UnitOfMeasure WHERE Code = 'pcs');
DECLARE @UomKg   UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM UnitOfMeasure WHERE Code = 'kg');
DECLARE @UomBox  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM UnitOfMeasure WHERE Code = 'box');
DECLARE @UomL    UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM UnitOfMeasure WHERE Code = 'L');
DECLARE @UomPack UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM UnitOfMeasure WHERE Code = 'pack');

-- 2. CATEGORIES (10 Categories)
DECLARE @CatFreshProduce UNIQUEIDENTIFIER = '794BF0D8-5BC1-4F1B-AC7B-93A852E061E0';
DECLARE @CatElectronics  UNIQUEIDENTIFIER = 'E0173156-E0A8-4C31-AF6B-46FF3312B49D';
DECLARE @CatDairy        UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000001';
DECLARE @CatBeverages    UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000002';
DECLARE @CatSnacks       UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000003';
DECLARE @CatMeat         UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000004';
DECLARE @CatMobile       UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000005';
DECLARE @CatComputers    UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000006';
DECLARE @CatOffice       UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000007';
DECLARE @CatAppliances   UNIQUEIDENTIFIER = 'A1000001-0000-0000-0000-000000000008';

INSERT INTO [Category] ([Id], [Name], [IsActive])
SELECT v.[Id], v.[Name], 1
FROM (VALUES
    (@CatFreshProduce, N'Fresh Produce'),
    (@CatElectronics,  N'Consumer Electronics'),
    (@CatDairy,        N'Dairy & Eggs'),
    (@CatBeverages,    N'Beverages'),
    (@CatSnacks,       N'Snacks & Confectionery'),
    (@CatMeat,         N'Meat & Seafood'),
    (@CatMobile,       N'Mobile & Accessories'),
    (@CatComputers,    N'Computer Hardware'),
    (@CatOffice,       N'Office Supplies'),
    (@CatAppliances,   N'Home Appliances')
) AS v([Id], [Name])
WHERE NOT EXISTS (SELECT 1 FROM [Category] c WHERE c.[Id] = v.[Id] OR c.[Name] = v.[Name]);

-- 3. BRANDS (14 Brands)
DECLARE @BrandApple    UNIQUEIDENTIFIER = 'CB4A4FE1-22D5-4BBA-9532-96114DFFFA6A';
DECLARE @BrandSamsung  UNIQUEIDENTIFIER = 'AB2601CB-D37D-48CF-B45F-DACE1D4C6294';
DECLARE @BrandXiaomi   UNIQUEIDENTIFIER = '60614C30-10FA-4211-BC26-9EC0947AEBC2';
DECLARE @BrandSony     UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000001';
DECLARE @BrandDell     UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000002';
DECLARE @BrandLG       UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000003';
DECLARE @BrandDole     UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000004';
DECLARE @BrandChiquita UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000005';
DECLARE @BrandNestle   UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000006';
DECLARE @BrandPepsiCo  UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000007';
DECLARE @BrandTyson    UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000008';
DECLARE @BrandHP       UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000009';
DECLARE @BrandLogitech UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000010';
DECLARE @BrandPhilips  UNIQUEIDENTIFIER = 'B2000001-0000-0000-0000-000000000011';

INSERT INTO [Brand] ([Id], [Name], [IsActive])
SELECT v.[Id], v.[Name], 1
FROM (VALUES
    (@BrandApple,    N'Apple'),
    (@BrandSamsung,  N'Samsung'),
    (@BrandXiaomi,   N'Xiaomi'),
    (@BrandSony,     N'Sony'),
    (@BrandDell,     N'Dell'),
    (@BrandLG,       N'LG'),
    (@BrandDole,     N'Dole'),
    (@BrandChiquita, N'Chiquita'),
    (@BrandNestle,   N'Nestle'),
    (@BrandPepsiCo,  N'PepsiCo'),
    (@BrandTyson,    N'Tyson Foods'),
    (@BrandHP,       N'HP'),
    (@BrandLogitech, N'Logitech'),
    (@BrandPhilips,  N'Philips')
) AS v([Id], [Name])
WHERE NOT EXISTS (SELECT 1 FROM [Brand] b WHERE b.[Id] = v.[Id] OR b.[Name] = v.[Name]);

-- 4. ADJUSTMENT REASONS
INSERT INTO [AdjustmentReason] ([Name], [Description], [IsActive])
SELECT v.[Name], v.[Description], 1
FROM (VALUES
    (N'Cycle Count Variance', N'Reconciliation from physical stock count'),
    (N'Damaged Goods',        N'Damaged or unsellable inventory'),
    (N'Expired Stock',        N'Past expiration date write-off'),
    (N'Opening Balance',      N'Initial warehouse stock entry')
) AS v([Name], [Description])
WHERE NOT EXISTS (SELECT 1 FROM [AdjustmentReason] a WHERE a.[Name] = v.[Name]);

-- 5. WAREHOUSES (3 Warehouses + Manager Assignment)
DECLARE @WhAmmanMain  UNIQUEIDENTIFIER = 'FE012011-9607-4CE1-BA62-A98E1878953B';
DECLARE @WhSouthAmman UNIQUEIDENTIFIER = '04383E59-4CA5-435A-AFD8-07ABB1F22D40';
DECLARE @WhIrbidTech  UNIQUEIDENTIFIER = 'C3000001-0000-0000-0000-000000000002';

INSERT INTO [Warehouse] ([Id], [Name], [Code], [Address], [IsActive], [CanAcceptAllCategories])
SELECT v.[Id], v.[Name], v.[Code], v.[Address], 1, v.[AllCats]
FROM (VALUES
    (@WhAmmanMain,  N'Amman Central DC',   'WH-CENTRAL', N'Amman Logistics Park, Gate 1', 1),
    (@WhSouthAmman, N'Sahab Regional Hub', 'WH-EAST',    N'Sahab Industrial Estate, Zone B', 1),
    (@WhIrbidTech,  N'Irbid Tech Hub',     'WH-TECH',    N'Irbid Cyber City, Sector 9', 0)
) AS v([Id], [Name], [Code], [Address], [AllCats])
WHERE NOT EXISTS (SELECT 1 FROM [Warehouse] w WHERE w.[Id] = v.[Id] OR w.[Code] = v.[Code]);

IF NOT EXISTS (SELECT 1 FROM WarehouseCategoryRestriction WHERE WarehouseId = @WhIrbidTech AND CategoryId = @CatElectronics)
    INSERT INTO WarehouseCategoryRestriction (WarehouseId, CategoryId) VALUES (@WhIrbidTech, @CatElectronics);
IF NOT EXISTS (SELECT 1 FROM WarehouseCategoryRestriction WHERE WarehouseId = @WhIrbidTech AND CategoryId = @CatMobile)
    INSERT INTO WarehouseCategoryRestriction (WarehouseId, CategoryId) VALUES (@WhIrbidTech, @CatMobile);
IF NOT EXISTS (SELECT 1 FROM WarehouseCategoryRestriction WHERE WarehouseId = @WhIrbidTech AND CategoryId = @CatComputers)
    INSERT INTO WarehouseCategoryRestriction (WarehouseId, CategoryId) VALUES (@WhIrbidTech, @CatComputers);

INSERT INTO WarehouseAssignment (Id, UserId, WarehouseId, Role, AssignedAt, IsActive)
SELECT NEWID(), @AdminUserId, w.Id, 2, SYSUTCDATETIME(), 1
FROM Warehouse w
WHERE NOT EXISTS (SELECT 1 FROM WarehouseAssignment wa WHERE wa.UserId = @AdminUserId AND wa.WarehouseId = w.Id);

-- 6. SUPPLIERS (5 Suppliers + Capabilities)
DECLARE @SupWasfi     UNIQUEIDENTIFIER = '8529CC8F-E94C-4249-AFC0-55BD3DBD671F';
DECLARE @SupCupertino UNIQUEIDENTIFIER = 'D4000001-0000-0000-0000-000000000001';
DECLARE @SupOrient    UNIQUEIDENTIFIER = 'D4000001-0000-0000-0000-000000000003';
DECLARE @SupLevant    UNIQUEIDENTIFIER = 'D4000001-0000-0000-0000-000000000004';
DECLARE @SupHomeTech  UNIQUEIDENTIFIER = 'D4000001-0000-0000-0000-000000000005';

INSERT INTO [Supplier] ([Id], [Name], [Email], [Phone], [IsActive], [CanSupplyAllCategories], [CanSupplyAllBrands])
SELECT v.[Id], v.[Name], v.[Email], v.[Phone], 1, v.[AllCats], v.[AllBrands]
FROM (VALUES
    (@SupWasfi,     N'Wasfi Global Distribution',          'orders@wasfi-dist.com',   '+96265001000', 1, 1),
    (@SupCupertino, N'Cupertino Direct (Apple Authorized)', 'orders@apple-levant.com', '+96265001111', 0, 0),
    (@SupOrient,    N'Orient Tech Wholesale',              'info@orienttech.jo',      '+96265003333', 0, 0),
    (@SupLevant,    N'Levant Beverage & Snack Co',         'orders@levantbev.com',    '+96265004444', 0, 0),
    (@SupHomeTech,  N'HomeTech Middle East',               'b2b@hometech-me.com',     '+96265005555', 0, 0)
) AS v([Id], [Name], [Email], [Phone], [AllCats], [AllBrands])
WHERE NOT EXISTS (SELECT 1 FROM [Supplier] s WHERE s.[Id] = v.[Id]);

INSERT INTO SupplierCategoryCapability (SupplierId, CategoryId)
SELECT v.SupId, v.CatId
FROM (VALUES
    (@SupCupertino, @CatElectronics), (@SupCupertino, @CatMobile),
    (@SupOrient, @CatMobile), (@SupOrient, @CatComputers),
    (@SupLevant, @CatBeverages), (@SupLevant, @CatSnacks),
    (@SupHomeTech, @CatAppliances), (@SupHomeTech, @CatElectronics)
) AS v(SupId, CatId)
WHERE NOT EXISTS (SELECT 1 FROM SupplierCategoryCapability scc WHERE scc.SupplierId = v.SupId AND scc.CategoryId = v.CatId);

INSERT INTO SupplierBrandCapability (SupplierId, BrandId)
SELECT v.SupId, v.BrandId
FROM (VALUES
    (@SupCupertino, @BrandApple),
    (@SupOrient, @BrandDell), (@SupOrient, @BrandHP), (@SupOrient, @BrandLogitech), (@SupOrient, @BrandSony),
    (@SupLevant, @BrandNestle), (@SupLevant, @BrandPepsiCo),
    (@SupHomeTech, @BrandPhilips), (@SupHomeTech, @BrandLG), (@SupHomeTech, @BrandSamsung)
) AS v(SupId, BrandId)
WHERE NOT EXISTS (SELECT 1 FROM SupplierBrandCapability sbc WHERE sbc.SupplierId = v.SupId AND sbc.BrandId = v.BrandId);

-- 7. CUSTOMERS (5 B2B Clients)
DECLARE @CustCarrefour   UNIQUEIDENTIFIER = 'E5000001-0000-0000-0000-000000000001';
DECLARE @CustSafeway     UNIQUEIDENTIFIER = 'E5000001-0000-0000-0000-000000000002';
DECLARE @CustCityMall    UNIQUEIDENTIFIER = 'E5000001-0000-0000-0000-000000000003';
DECLARE @CustTechMart    UNIQUEIDENTIFIER = 'E5000001-0000-0000-0000-000000000004';
DECLARE @CustLocalGrocer UNIQUEIDENTIFIER = 'E5000001-0000-0000-0000-000000000005';

INSERT INTO [Customer] ([Id], [Name], [Email], [Phone], [IsActive])
SELECT v.[Id], v.[Name], v.[Email], v.[Phone], 1
FROM (VALUES
    (@CustCarrefour,   N'Carrefour Jordan (Majid Al Futtaim)', 'purchasing@carrefour-jo.com',        '+96265801000'),
    (@CustSafeway,     N'Safeway Jordan Co',                   'procurement@safeway.com.jo',         '+96265802000'),
    (@CustCityMall,    N'CityMall Electronics Hyper',          'inventory@citymallelectronics.jo',   '+96265803000'),
    (@CustTechMart,    N'TechMart Levant Retailers',           'tech@techmart.jo',                   '+96265804000'),
    (@CustLocalGrocer, N'Al-Bustan Supermarket Network',       'albustan@grocery.jo',                '+96265805000')
) AS v([Id], [Name], [Email], [Phone])
WHERE NOT EXISTS (SELECT 1 FROM [Customer] c WHERE c.[Id] = v.[Id]);

-- 8. 25 REALISTIC PRODUCTS
DECLARE @ProductsToSeed TABLE (
    Id UNIQUEIDENTIFIER,
    Name NVARCHAR(200),
    Sku VARCHAR(50),
    CategoryId UNIQUEIDENTIFIER,
    BrandId UNIQUEIDENTIFIER,
    UomId UNIQUEIDENTIFIER,
    ReorderThreshold INT,
    SellingPrice DECIMAL(18,2)
);

INSERT INTO @ProductsToSeed VALUES
('F6000001-0000-0000-0000-000000000001', N'Dole Organic Cavendish Bananas',                 'PRD-BAN-DOLE',    @CatFreshProduce, @BrandDole,     @UomKg,   25,   1.85),
('F6000001-0000-0000-0000-000000000004', N'Jordan Valley Potatoes 5kg Bag',                 'PRD-POT-5KG',     @CatFreshProduce, NULL,           @UomBox,  20,   4.50),
('F6000001-0000-0000-0000-000000000008', N'Fresh Whole Milk 1L Bottle',                     'PRD-MLK-1L',      @CatDairy,        NULL,           @UomL,    40,   1.65),
('F6000001-0000-0000-0000-000000000009', N'Farm Fresh White Eggs 30-Pack Tray',             'PRD-EGG-30PK',    @CatDairy,        NULL,           @UomBox,  25,   4.25),
('F6000001-0000-0000-0000-000000000014', N'Pepsi Cola Can 330ml (Pack of 24)',              'PRD-PEP-330ML',   @CatBeverages,    @BrandPepsiCo,  @UomBox,  30,  11.50),
('F6000001-0000-0000-0000-000000000016', N'Nescafe Classic Instant Coffee 200g Jar',        'PRD-COF-NES200',  @CatBeverages,    @BrandNestle,   @UomPcs,  20,   8.90),
('F6000001-0000-0000-0000-000000000017', N'Nestle Pure Life Mineral Water 500ml x 12',      'PRD-WTR-NESTLE',  @CatBeverages,    @BrandNestle,   @UomPack, 50,   3.25),
('F6000001-0000-0000-0000-000000000020', N'KitKat 4-Finger Milk Chocolate 41.5g x 24',      'PRD-KIT-24PK',    @CatSnacks,       @BrandNestle,   @UomBox,  20,  18.50),
('F6000001-0000-0000-0000-000000000021', N'Lays Salted Potato Chips 170g',                  'PRD-LAY-SALT',    @CatSnacks,       @BrandPepsiCo,  @UomPcs,  35,   1.75),
('F6000001-0000-0000-0000-000000000026', N'Tyson Fresh Boneless Chicken Breast 1kg',        'PRD-TYS-CHK1KG',  @CatMeat,         @BrandTyson,    @UomKg,   20,   6.40),
('F6000001-0000-0000-0000-000000000032', N'Sony BRAVIA 55-Inch 4K OLED Smart TV',           'PRD-SNY-TV55',    @CatElectronics,  @BrandSony,     @UomPcs,   5, 1199.00),
('F6000001-0000-0000-0000-000000000033', N'Sony WH-1000XM5 Noise Cancelling Headphones',    'PRD-SNY-XM5',     @CatElectronics,  @BrandSony,     @UomPcs,  10,  349.00),
('F6000001-0000-0000-0000-000000000035', N'LG 65-Inch QNED 4K HDR Smart TV',                'PRD-LG-QNED65',   @CatElectronics,  @BrandLG,       @UomPcs,   4, 1349.00),
('F6000001-0000-0000-0000-000000000038', N'Apple AirPods Pro 2 with USB-C MagSafe',         'PRD-APL-AIRPOD2', @CatElectronics,  @BrandApple,    @UomPcs,  15,  249.00),
('F6000001-0000-0000-0000-000000000039', N'Apple iPhone 16 Pro 256GB Desert Titanium',      'PRD-APL-IP16PRO', @CatMobile,       @BrandApple,    @UomPcs,   8, 1099.00),
('F6000001-0000-0000-0000-000000000041', N'Apple 20W USB-C Fast Power Adapter',             'PRD-APL-20WCHG',  @CatMobile,       @BrandApple,    @UomPcs,  25,   19.99),
('F6000001-0000-0000-0000-000000000042', N'Samsung Galaxy S24 FE 256GB Graphite',           'PRD-SAM-S24FE',   @CatMobile,       @BrandSamsung,  @UomPcs,   8,  649.00),
('F6000001-0000-0000-0000-000000000046', N'Xiaomi Redmi Note 13 Pro 256GB Midnight Black',  'PRD-XIA-RN13PR',  @CatMobile,       @BrandXiaomi,   @UomPcs,  12,  319.00),
('F6000001-0000-0000-0000-000000000047', N'Dell XPS 15 9530 i9 32GB 1TB RTX4070',           'PRD-DEL-XPS15',   @CatComputers,    @BrandDell,     @UomPcs,   4, 2199.00),
('F6000001-0000-0000-0000-000000000048', N'Dell UltraSharp 27-Inch 4K USB-C Hub Monitor',   'PRD-DEL-U274K',   @CatComputers,    @BrandDell,     @UomPcs,   6,  579.00),
('F6000001-0000-0000-0000-000000000051', N'Logitech MX Master 3S Wireless Performance Mouse','PRD-LOG-MXM3S',  @CatComputers,    @BrandLogitech, @UomPcs,  15,   99.00),
('F6000001-0000-0000-0000-000000000052', N'Logitech MX Keys S Wireless Keyboard',           'PRD-LOG-MXKEYS',  @CatComputers,    @BrandLogitech, @UomPcs,  12,  109.00),
('F6000001-0000-0000-0000-000000000054', N'Double A Premium A4 Copy Paper 80gsm 500 Sheets','PRD-OFC-PAPA4',  @CatOffice,       NULL,           @UomBox,  30,   24.50),
('F6000001-0000-0000-0000-000000000059', N'HP Original 106A Black Laser Toner Cartridge',   'PRD-HP-TNR106',   @CatOffice,       @BrandHP,       @UomPcs,  10,   59.00),
('F6000001-0000-0000-0000-000000000060', N'Philips Premium Airfryer XXL 7.2L Connected',    'PRD-PHI-AIRXXL',  @CatAppliances,   @BrandPhilips,  @UomPcs,   6,  279.00);

INSERT INTO [Product] ([Id], [Name], [SKU], [CategoryId], [BrandId], [UnitOfMeasureId], [ReorderThreshold], [SellingPrice], [IsActive])
SELECT s.Id, s.Name, s.Sku, s.CategoryId, s.BrandId, s.UomId, s.ReorderThreshold, s.SellingPrice, 1
FROM @ProductsToSeed s
WHERE NOT EXISTS (SELECT 1 FROM [Product] p WHERE p.[SKU] = s.Sku OR p.[Id] = s.Id);

-- 9. SUPPLIER PRODUCT LINKS & INITIAL SUPPLIER STOCK
INSERT INTO SupplierProduct (Id, SupplierId, ProductId, SupplierProductCode, LastPurchasePrice, LeadTimeDays, IsPreferred, IsActive)
SELECT NEWID(), v.SupId, v.ProdId, v.SupCode, v.Cost, v.LeadDays, 1, 1
FROM (VALUES
    (@SupCupertino, 'F6000001-0000-0000-0000-000000000038', 'APL-APP2',   195.00, 3),
    (@SupCupertino, 'F6000001-0000-0000-0000-000000000039', 'APL-16PRO',  920.00, 4),
    (@SupCupertino, 'F6000001-0000-0000-0000-000000000041', 'APL-20WC',    12.50, 2),
    (@SupOrient,    'F6000001-0000-0000-0000-000000000032', 'SNY-TV55',   950.00, 5),
    (@SupOrient,    'F6000001-0000-0000-0000-000000000033', 'SNY-XM5',    275.00, 3),
    (@SupOrient,    'F6000001-0000-0000-0000-000000000047', 'DEL-XPS15', 1820.00, 5),
    (@SupOrient,    'F6000001-0000-0000-0000-000000000048', 'DEL-U274K',  460.00, 4),
    (@SupOrient,    'F6000001-0000-0000-0000-000000000051', 'LOG-MXM3S',   74.00, 2),
    (@SupLevant,    'F6000001-0000-0000-0000-000000000014', 'PEP-24PK',     8.40, 2),
    (@SupLevant,    'F6000001-0000-0000-0000-000000000016', 'NES-200G',     6.20, 2),
    (@SupLevant,    'F6000001-0000-0000-0000-000000000020', 'KIT-24PK',    13.80, 2),
    (@SupHomeTech,  'F6000001-0000-0000-0000-000000000035', 'LG-QNED65', 1080.00, 5),
    (@SupHomeTech,  'F6000001-0000-0000-0000-000000000042', 'SAM-S24FE',  520.00, 3),
    (@SupHomeTech,  'F6000001-0000-0000-0000-000000000060', 'PHI-AIRXXL', 210.00, 4),
    (@SupWasfi,     'F6000001-0000-0000-0000-000000000001', 'WSF-BAN',      1.20, 1),
    (@SupWasfi,     'F6000001-0000-0000-0000-000000000008', 'WSF-MLK',      1.15, 1),
    (@SupWasfi,     'F6000001-0000-0000-0000-000000000054', 'WSF-PAPA4',   18.50, 2)
) AS v(SupId, ProdId, SupCode, Cost, LeadDays)
WHERE NOT EXISTS (SELECT 1 FROM SupplierProduct sp WHERE sp.SupplierId = v.SupId AND sp.ProductId = v.ProdId);

INSERT INTO SupplierStockMovement (Id, SupplierId, ProductId, MovementType, Quantity, UnitCost, ReferenceType, ReferenceId, Notes, CreatedByUserId, CreatedAt)
SELECT NEWID(), sp.SupplierId, sp.ProductId, 'ExternalReplenishment', 250.000, sp.LastPurchasePrice, 'SeedInit', CONVERT(NVARCHAR(100), sp.Id), N'Initial vendor stock allocation', @AdminUserId, SYSUTCDATETIME()
FROM SupplierProduct sp
WHERE NOT EXISTS (SELECT 1 FROM SupplierStockMovement ssm WHERE ssm.ReferenceType = 'SeedInit' AND ssm.ReferenceId = CONVERT(NVARCHAR(100), sp.Id));

-- 10. MODERATE SAMPLE PURCHASE ORDERS, SALES ORDERS & WAREHOUSE STOCK MOVEMENTS
IF NOT EXISTS (SELECT 1 FROM PurchaseOrder WHERE PurchaseOrderNumber = 'PO-2026-0001')
BEGIN
    DECLARE @Po1 UNIQUEIDENTIFIER = NEWID();
    INSERT INTO PurchaseOrder (Id, PurchaseOrderNumber, SupplierId, WarehouseId, OrderDate, ExpectedDeliveryDate, Status, Notes, CreatedByUserId)
    VALUES (@Po1, 'PO-2026-0001', @SupCupertino, @WhIrbidTech, DATEADD(DAY, -10, SYSUTCDATETIME()), DATEADD(DAY, -7, SYSUTCDATETIME()), 'Received', N'Initial Apple stock for Irbid Tech Hub', @AdminUserId);

    INSERT INTO PurchaseOrderLine (Id, PurchaseOrderId, LineNumber, ProductId, QuantityOrdered, QuantityReceived, UnitCost) VALUES
    (NEWID(), @Po1, 1, 'F6000001-0000-0000-0000-000000000038', 45.000, 45.000, 195.00),
    (NEWID(), @Po1, 2, 'F6000001-0000-0000-0000-000000000039', 18.000, 18.000, 920.00),
    (NEWID(), @Po1, 3, 'F6000001-0000-0000-0000-000000000041', 60.000, 60.000,  12.50);

    INSERT INTO StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt) VALUES
    (NEWID(), 'F6000001-0000-0000-0000-000000000038', @WhIrbidTech, 45.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0001#1', @AdminUserId, DATEADD(DAY, -7, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000039', @WhIrbidTech, 18.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0001#2', @AdminUserId, DATEADD(DAY, -7, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000041', @WhIrbidTech, 60.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0001#3', @AdminUserId, DATEADD(DAY, -7, SYSUTCDATETIME()));
END;

IF NOT EXISTS (SELECT 1 FROM PurchaseOrder WHERE PurchaseOrderNumber = 'PO-2026-0002')
BEGIN
    DECLARE @Po2 UNIQUEIDENTIFIER = NEWID();
    INSERT INTO PurchaseOrder (Id, PurchaseOrderNumber, SupplierId, WarehouseId, OrderDate, ExpectedDeliveryDate, Status, Notes, CreatedByUserId)
    VALUES (@Po2, 'PO-2026-0002', @SupOrient, @WhIrbidTech, DATEADD(DAY, -8, SYSUTCDATETIME()), DATEADD(DAY, -5, SYSUTCDATETIME()), 'Received', N'Monitors, laptops, and accessories', @AdminUserId);

    INSERT INTO PurchaseOrderLine (Id, PurchaseOrderId, LineNumber, ProductId, QuantityOrdered, QuantityReceived, UnitCost) VALUES
    (NEWID(), @Po2, 1, 'F6000001-0000-0000-0000-000000000047', 10.000, 10.000, 1820.00),
    (NEWID(), @Po2, 2, 'F6000001-0000-0000-0000-000000000048', 16.000, 16.000,  460.00),
    (NEWID(), @Po2, 3, 'F6000001-0000-0000-0000-000000000051',  8.000,  8.000,   74.00); -- intentionally below ReorderThreshold (15)

    INSERT INTO StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt) VALUES
    (NEWID(), 'F6000001-0000-0000-0000-000000000047', @WhIrbidTech, 10.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0002#1', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000048', @WhIrbidTech, 16.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0002#2', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000051', @WhIrbidTech,  8.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0002#3', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME()));
END;

IF NOT EXISTS (SELECT 1 FROM PurchaseOrder WHERE PurchaseOrderNumber = 'PO-2026-0003')
BEGIN
    DECLARE @Po3 UNIQUEIDENTIFIER = NEWID();
    INSERT INTO PurchaseOrder (Id, PurchaseOrderNumber, SupplierId, WarehouseId, OrderDate, ExpectedDeliveryDate, Status, Notes, CreatedByUserId)
    VALUES (@Po3, 'PO-2026-0003', @SupWasfi, @WhAmmanMain, DATEADD(DAY, -6, SYSUTCDATETIME()), DATEADD(DAY, -4, SYSUTCDATETIME()), 'Received', N'Central DC grocery & office opening stock', @AdminUserId);

    INSERT INTO PurchaseOrderLine (Id, PurchaseOrderId, LineNumber, ProductId, QuantityOrdered, QuantityReceived, UnitCost) VALUES
    (NEWID(), @Po3, 1, 'F6000001-0000-0000-0000-000000000001', 120.000, 120.000,  1.20),
    (NEWID(), @Po3, 2, 'F6000001-0000-0000-0000-000000000008', 150.000, 150.000,  1.15),
    (NEWID(), @Po3, 3, 'F6000001-0000-0000-0000-000000000014',  80.000,  80.000,  8.40),
    (NEWID(), @Po3, 4, 'F6000001-0000-0000-0000-000000000054',  90.000,  90.000, 18.50),
    (NEWID(), @Po3, 5, 'F6000001-0000-0000-0000-000000000060',  14.000,  14.000, 210.00);

    INSERT INTO StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt) VALUES
    (NEWID(), 'F6000001-0000-0000-0000-000000000001', @WhAmmanMain, 120.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0003#1', @AdminUserId, DATEADD(DAY, -4, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000008', @WhAmmanMain, 150.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0003#2', @AdminUserId, DATEADD(DAY, -4, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000014', @WhAmmanMain,  80.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0003#3', @AdminUserId, DATEADD(DAY, -4, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000054', @WhAmmanMain,  90.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0003#4', @AdminUserId, DATEADD(DAY, -4, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000060', @WhAmmanMain,  14.000, 'Purchase', 'PurchaseOrder', 'PO-2026-0003#5', @AdminUserId, DATEADD(DAY, -4, SYSUTCDATETIME()));
END;

-- Opening stock in Sahab Regional Hub (WH-EAST) so all 3 warehouses have inventory
IF NOT EXISTS (SELECT 1 FROM StockMovement WHERE ReferenceType = 'SeedOpening' AND WarehouseId = @WhSouthAmman)
BEGIN
    INSERT INTO StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt) VALUES
    (NEWID(), 'F6000001-0000-0000-0000-000000000004', @WhSouthAmman,  55.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#1', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000009', @WhSouthAmman,  18.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#2', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())), -- below ReorderThreshold (25)
    (NEWID(), 'F6000001-0000-0000-0000-000000000016', @WhSouthAmman,  48.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#3', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000017', @WhSouthAmman, 140.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#4', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000020', @WhSouthAmman,  36.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#5', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000021', @WhSouthAmman,  95.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#6', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000026', @WhSouthAmman,  42.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#7', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000032', @WhSouthAmman,  12.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#8', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000033', @WhSouthAmman,  24.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#9', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000042', @WhSouthAmman,  15.000, 'AdjustmentIn', 'SeedOpening', 'WH-EAST#10', @AdminUserId, DATEADD(DAY, -5, SYSUTCDATETIME()));
END;

-- Sample fulfilled Sales Orders for Dashboard & Analytics activity
IF NOT EXISTS (SELECT 1 FROM SalesOrder WHERE SalesOrderNumber = 'SO-2026-0001')
BEGIN
    DECLARE @So1 UNIQUEIDENTIFIER = NEWID();
    INSERT INTO SalesOrder (Id, SalesOrderNumber, CustomerId, WarehouseId, OrderDate, Status, Notes, CreatedByUserId)
    VALUES (@So1, 'SO-2026-0001', @CustCityMall, @WhIrbidTech, DATEADD(DAY, -3, SYSUTCDATETIME()), 'Fulfilled', N'Retail electronics restock', @AdminUserId);

    INSERT INTO SalesOrderLine (Id, SalesOrderId, LineNumber, ProductId, QuantityOrdered, QuantityFulfilled, UnitPrice) VALUES
    (NEWID(), @So1, 1, 'F6000001-0000-0000-0000-000000000038', 10.000, 10.000,  249.00),
    (NEWID(), @So1, 2, 'F6000001-0000-0000-0000-000000000039',  4.000,  4.000, 1099.00);

    INSERT INTO StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt) VALUES
    (NEWID(), 'F6000001-0000-0000-0000-000000000038', @WhIrbidTech, 10.000, 'Sale', 'SalesOrder', 'SO-2026-0001#1', @AdminUserId, DATEADD(DAY, -3, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000039', @WhIrbidTech,  4.000, 'Sale', 'SalesOrder', 'SO-2026-0001#2', @AdminUserId, DATEADD(DAY, -3, SYSUTCDATETIME()));
END;

IF NOT EXISTS (SELECT 1 FROM SalesOrder WHERE SalesOrderNumber = 'SO-2026-0002')
BEGIN
    DECLARE @So2 UNIQUEIDENTIFIER = NEWID();
    INSERT INTO SalesOrder (Id, SalesOrderNumber, CustomerId, WarehouseId, OrderDate, Status, Notes, CreatedByUserId)
    VALUES (@So2, 'SO-2026-0002', @CustCarrefour, @WhAmmanMain, DATEADD(DAY, -2, SYSUTCDATETIME()), 'Fulfilled', N'Hypermarket beverage & produce order', @AdminUserId);

    INSERT INTO SalesOrderLine (Id, SalesOrderId, LineNumber, ProductId, QuantityOrdered, QuantityFulfilled, UnitPrice) VALUES
    (NEWID(), @So2, 1, 'F6000001-0000-0000-0000-000000000001', 25.000, 25.000,  1.85),
    (NEWID(), @So2, 2, 'F6000001-0000-0000-0000-000000000014', 15.000, 15.000, 11.50);

    INSERT INTO StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt) VALUES
    (NEWID(), 'F6000001-0000-0000-0000-000000000001', @WhAmmanMain, 25.000, 'Sale', 'SalesOrder', 'SO-2026-0002#1', @AdminUserId, DATEADD(DAY, -2, SYSUTCDATETIME())),
    (NEWID(), 'F6000001-0000-0000-0000-000000000014', @WhAmmanMain, 15.000, 'Sale', 'SalesOrder', 'SO-2026-0002#2', @AdminUserId, DATEADD(DAY, -2, SYSUTCDATETIME()));
END;

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM UnitOfMeasure)   AS UnitsOfMeasure,
    (SELECT COUNT(*) FROM Category)        AS Categories,
    (SELECT COUNT(*) FROM Brand)           AS Brands,
    (SELECT COUNT(*) FROM Warehouse)       AS Warehouses,
    (SELECT COUNT(*) FROM Supplier)        AS Suppliers,
    (SELECT COUNT(*) FROM Customer)        AS Customers,
    (SELECT COUNT(*) FROM Product)         AS Products,
    (SELECT COUNT(*) FROM PurchaseOrder)   AS PurchaseOrders,
    (SELECT COUNT(*) FROM SalesOrder)      AS SalesOrders,
    (SELECT COUNT(*) FROM StockMovement)   AS StockMovements;
