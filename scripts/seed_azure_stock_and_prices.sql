-- =========================================================================================
-- Stockly Azure SQL Demo Top-Up Script (Idempotent, Non-Destructive)
-- 1. Populates DefaultSellingPrice for any active Product where it is NULL or <= 0.
-- 2. Fills warehouse stock (AdjustmentIn ledger entries) across all active warehouses
--    for eligible existing products that currently have zero or low stock, respecting
--    each warehouse's CanAcceptAllCategories / WarehouseCategoryRestriction rules.
-- Does NOT add new products or categories, and does NOT delete or reset any data.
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
    THROW 50001, 'No user found in AspNetUsers.', 1;

DECLARE @OpeningReasonId UNIQUEIDENTIFIER = (
    SELECT TOP 1 Id FROM AdjustmentReason WHERE Name = N'Opening Balance'
);

-- 1. FILL MISSING DEFAULT SELLING PRICES ON EXISTING PRODUCTS
UPDATE p
SET p.DefaultSellingPrice = CASE
        WHEN p.SellingPrice IS NOT NULL AND p.SellingPrice > 0 THEN p.SellingPrice
        ELSE 19.99
    END
FROM [Product] p
WHERE p.IsActive = 1
  AND (p.DefaultSellingPrice IS NULL OR p.DefaultSellingPrice <= 0);

-- 2. FILL WAREHOUSE STOCKS FOR ALL ELIGIBLE (WAREHOUSE, PRODUCT) PAIRS WITH ZERO OR LOW STOCK
;WITH CurrentStock AS (
    SELECT
        sm.WarehouseId,
        sm.ProductId,
        SUM(
            CASE
                WHEN sm.MovementType IN ('Purchase', 'AdjustmentIn', 'TransferIn') THEN sm.Quantity
                ELSE -sm.Quantity
            END
        ) AS NetQty
    FROM StockMovement sm
    GROUP BY sm.WarehouseId, sm.ProductId
),
EligiblePairs AS (
    SELECT
        w.Id AS WarehouseId,
        w.Code AS WarehouseCode,
        p.Id AS ProductId,
        p.SKU AS ProductSku,
        COALESCE(cs.NetQty, 0) AS CurrentQty,
        CAST(
            CASE
                WHEN w.Code = 'WH-CENTRAL' THEN
                    CASE WHEN p.ReorderThreshold * 3 > 45 THEN p.ReorderThreshold * 3 ELSE 45 END
                WHEN w.Code = 'WH-EAST' THEN
                    CASE WHEN p.ReorderThreshold * 2 > 30 THEN p.ReorderThreshold * 2 ELSE 30 END
                ELSE
                    CASE WHEN p.ReorderThreshold * 2 > 25 THEN p.ReorderThreshold * 2 ELSE 25 END
            END
        AS DECIMAL(18,3)) AS TargetQty,
        COALESCE(
            (
                SELECT TOP 1 sp.LastPurchasePrice
                FROM SupplierProduct sp
                WHERE sp.ProductId = p.Id AND sp.IsActive = 1 AND sp.LastPurchasePrice > 0
                ORDER BY sp.IsPreferred DESC, sp.LastPurchasePrice ASC
            ),
            ROUND(COALESCE(p.DefaultSellingPrice, p.SellingPrice, 10.00) * 0.72, 2)
        ) AS EstimatedUnitCost
    FROM Warehouse w
    CROSS JOIN Product p
    LEFT JOIN CurrentStock cs ON cs.WarehouseId = w.Id AND cs.ProductId = p.Id
    WHERE w.IsActive = 1
      AND p.IsActive = 1
      AND (
          w.CanAcceptAllCategories = 1
          OR EXISTS (
              SELECT 1
              FROM WarehouseCategoryRestriction wcr
              WHERE wcr.WarehouseId = w.Id
                AND wcr.CategoryId = p.CategoryId
          )
      )
)
INSERT INTO StockMovement (
    Id,
    ProductId,
    WarehouseId,
    Quantity,
    MovementType,
    AdjustmentReasonId,
    ReferenceType,
    ReferenceId,
    CreatedByUserId,
    CreatedAt,
    UnitCost
)
SELECT
    NEWID(),
    ep.ProductId,
    ep.WarehouseId,
    CAST(ep.TargetQty - ep.CurrentQty AS DECIMAL(18,3)),
    'AdjustmentIn',
    @OpeningReasonId,
    'SeedDemoTopUp',
    CONCAT(ep.WarehouseCode, '#', ep.ProductSku),
    @AdminUserId,
    DATEADD(HOUR, -2, SYSUTCDATETIME()),
    ep.EstimatedUnitCost
FROM EligiblePairs ep
WHERE ep.CurrentQty < 15
  AND ep.TargetQty > ep.CurrentQty
  AND NOT EXISTS (
      SELECT 1
      FROM StockMovement sm
      WHERE sm.ReferenceType = 'SeedDemoTopUp'
        AND sm.ReferenceId = CONCAT(ep.WarehouseCode, '#', ep.ProductSku)
  );

COMMIT TRANSACTION;

-- Verification summary
SELECT
    COUNT(*) AS ActiveProducts,
    SUM(CASE WHEN DefaultSellingPrice IS NOT NULL AND DefaultSellingPrice > 0 THEN 1 ELSE 0 END) AS ProductsWithDefaultPrice
FROM Product
WHERE IsActive = 1;

SELECT
    w.Code,
    w.Name,
    COUNT(DISTINCT sm.ProductId) AS StockedProducts,
    CAST(SUM(CASE WHEN sm.MovementType IN ('Purchase', 'AdjustmentIn', 'TransferIn') THEN sm.Quantity ELSE -sm.Quantity END) AS INT) AS TotalUnits
FROM Warehouse w
LEFT JOIN StockMovement sm ON sm.WarehouseId = w.Id
WHERE w.IsActive = 1
GROUP BY w.Code, w.Name
ORDER BY w.Code;
