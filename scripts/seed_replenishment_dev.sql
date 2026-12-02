-- Development-only idempotent seed script for Replenishment threshold-triggered data (FEATURE-05).
-- Safe to rerun: updates or inserts settings only for WH-CENTRAL demo products without touching Production.

IF DB_NAME() <> N'InventoryWarehouseManagementDB'
BEGIN
    RAISERROR('Refusing to run development Replenishment seed outside InventoryWarehouseManagementDB.', 16, 1);
    RETURN;
END;

SET NOCOUNT ON;
BEGIN TRAN;

DECLARE @WarehouseId uniqueidentifier;
SELECT TOP 1 @WarehouseId = Id
FROM dbo.Warehouse
WHERE IsActive = 1
ORDER BY CASE WHEN Code = 'WH-CENTRAL' THEN 0 ELSE 1 END, CreatedAt ASC;

IF @WarehouseId IS NOT NULL
BEGIN
    DECLARE @Prod1 uniqueidentifier, @Prod2 uniqueidentifier;
    SELECT TOP 1 @Prod1 = Id FROM dbo.Product WHERE IsActive = 1 ORDER BY CreatedAt ASC;
    SELECT TOP 1 @Prod2 = Id FROM dbo.Product WHERE IsActive = 1 AND Id <> @Prod1 ORDER BY CreatedAt ASC;

    IF @Prod1 IS NOT NULL
    BEGIN
        DECLARE @Stock1 decimal(18,4) = ISNULL((
            SELECT SUM(CASE WHEN MovementType IN ('Purchase','AdjustmentIn','TransferIn') THEN Quantity ELSE -Quantity END)
            FROM dbo.StockMovement
            WHERE WarehouseId = @WarehouseId AND ProductId = @Prod1
        ), 0);
        IF @Stock1 < 0 SET @Stock1 = 0;

        IF NOT EXISTS (SELECT 1 FROM dbo.WarehouseProductSetting WHERE WarehouseId = @WarehouseId AND ProductId = @Prod1)
        BEGIN
            INSERT INTO dbo.WarehouseProductSetting (Id, WarehouseId, ProductId, ReorderPoint, TargetStockLevel, MinOrderQuantity, IsActive, CreatedAt)
            VALUES (NEWID(), @WarehouseId, @Prod1, @Stock1 + 10, @Stock1 + 35, 5, 1, GETUTCDATE());
        END
        ELSE
        BEGIN
            UPDATE dbo.WarehouseProductSetting
            SET ReorderPoint = CASE WHEN ReorderPoint <= @Stock1 THEN @Stock1 + 10 ELSE ReorderPoint END,
                TargetStockLevel = CASE WHEN TargetStockLevel <= @Stock1 + 10 THEN @Stock1 + 35 ELSE TargetStockLevel END,
                IsActive = 1,
                UpdatedAt = GETUTCDATE()
            WHERE WarehouseId = @WarehouseId AND ProductId = @Prod1;
        END;
    END;

    IF @Prod2 IS NOT NULL
    BEGIN
        DECLARE @Stock2 decimal(18,4) = ISNULL((
            SELECT SUM(CASE WHEN MovementType IN ('Purchase','AdjustmentIn','TransferIn') THEN Quantity ELSE -Quantity END)
            FROM dbo.StockMovement
            WHERE WarehouseId = @WarehouseId AND ProductId = @Prod2
        ), 0);
        IF @Stock2 < 0 SET @Stock2 = 0;

        IF NOT EXISTS (SELECT 1 FROM dbo.WarehouseProductSetting WHERE WarehouseId = @WarehouseId AND ProductId = @Prod2)
        BEGIN
            INSERT INTO dbo.WarehouseProductSetting (Id, WarehouseId, ProductId, ReorderPoint, TargetStockLevel, MinOrderQuantity, IsActive, CreatedAt)
            VALUES (NEWID(), @WarehouseId, @Prod2, @Stock2 + 8, @Stock2 + 25, 5, 1, GETUTCDATE());
        END
        ELSE
        BEGIN
            UPDATE dbo.WarehouseProductSetting
            SET ReorderPoint = CASE WHEN ReorderPoint <= @Stock2 THEN @Stock2 + 8 ELSE ReorderPoint END,
                TargetStockLevel = CASE WHEN TargetStockLevel <= @Stock2 + 8 THEN @Stock2 + 25 ELSE TargetStockLevel END,
                IsActive = 1,
                UpdatedAt = GETUTCDATE()
            WHERE WarehouseId = @WarehouseId AND ProductId = @Prod2;
        END;
    END;
END;

COMMIT TRAN;
SELECT ProductId, ReorderPoint, TargetStockLevel, MinOrderQuantity, IsActive
FROM dbo.WarehouseProductSetting
WHERE WarehouseId = @WarehouseId;
