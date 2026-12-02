-- Development-only idempotent seed script for Stock Counting demonstrations (BUG-10).
-- Safe to rerun: inserts only if CNT-DEV-DRAFT / CNT-DEV-REVIEW do not already exist.
-- Never run against Production databases.

IF DB_NAME() <> N'InventoryWarehouseManagementDB'
BEGIN
    RAISERROR('Refusing to run development Stock Counting seed outside InventoryWarehouseManagementDB.', 16, 1);
    RETURN;
END;

SET NOCOUNT ON;
BEGIN TRAN;

DECLARE @WarehouseId uniqueidentifier;
SELECT TOP 1 @WarehouseId = Id
FROM dbo.Warehouse
WHERE IsActive = 1
ORDER BY CASE WHEN Code = 'WH-CENTRAL' THEN 0 ELSE 1 END, CreatedAt ASC;

DECLARE @ActorId nvarchar(450);
SELECT TOP 1 @ActorId = Id FROM dbo.AspNetUsers ORDER BY CreatedAt ASC;

IF @WarehouseId IS NOT NULL AND @ActorId IS NOT NULL
BEGIN
    DECLARE @Prod1 uniqueidentifier, @Prod2 uniqueidentifier;
    SELECT TOP 1 @Prod1 = Id FROM dbo.Product WHERE IsActive = 1 ORDER BY CreatedAt ASC;
    SELECT TOP 1 @Prod2 = Id FROM dbo.Product WHERE IsActive = 1 AND Id <> @Prod1 ORDER BY CreatedAt ASC;

    IF @Prod1 IS NOT NULL AND @Prod2 IS NOT NULL
    BEGIN
        -- Ensure baseline ledger stock exists for @Prod1 and @Prod2 in @WarehouseId
        DECLARE @Stock1 decimal(18,4) = (
            SELECT ISNULL(SUM(CASE WHEN MovementType IN ('Purchase','AdjustmentIn','TransferIn') THEN Quantity ELSE -Quantity END), 0)
            FROM dbo.StockMovement
            WHERE WarehouseId = @WarehouseId AND ProductId = @Prod1
        );
        IF @Stock1 <= 0
        BEGIN
            INSERT INTO dbo.StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt)
            VALUES (NEWID(), @Prod1, @WarehouseId, 20, 'Purchase', 'DEV-SEED', 'SEED-CNT-1', @ActorId, GETUTCDATE());
            SET @Stock1 = 20;
        END;

        DECLARE @Stock2 decimal(18,4) = (
            SELECT ISNULL(SUM(CASE WHEN MovementType IN ('Purchase','AdjustmentIn','TransferIn') THEN Quantity ELSE -Quantity END), 0)
            FROM dbo.StockMovement
            WHERE WarehouseId = @WarehouseId AND ProductId = @Prod2
        );
        IF @Stock2 <= 0
        BEGIN
            INSERT INTO dbo.StockMovement (Id, ProductId, WarehouseId, Quantity, MovementType, ReferenceType, ReferenceId, CreatedByUserId, CreatedAt)
            VALUES (NEWID(), @Prod2, @WarehouseId, 15, 'Purchase', 'DEV-SEED', 'SEED-CNT-2', @ActorId, GETUTCDATE());
            SET @Stock2 = 15;
        END;

        -- 1. Draft session ready for recording counts
        IF NOT EXISTS (SELECT 1 FROM dbo.StockCountSession WHERE SessionNumber = N'CNT-DEV-DRAFT')
        BEGIN
            DECLARE @DraftId uniqueidentifier = NEWID();
            INSERT INTO dbo.StockCountSession (Id, SessionNumber, WarehouseId, Status, CountType, Notes, CreatedByUserId, CreatedAt)
            VALUES (@DraftId, N'CNT-DEV-DRAFT', @WarehouseId, 'Draft', 'SelectedProducts', N'Development demo count session (ready to count and submit).', @ActorId, GETUTCDATE());

            INSERT INTO dbo.StockCountItem (Id, StockCountSessionId, ProductId, SystemQuantity, CountedQuantity, DiscrepancyQuantity, Notes)
            VALUES
                (NEWID(), @DraftId, @Prod1, @Stock1, NULL, NULL, N'Pending count'),
                (NEWID(), @DraftId, @Prod2, @Stock2, NULL, NULL, N'Pending count');
        END;

        -- 2. Submitted session demonstrating matching & mismatching variance ready for Manager/Admin review
        IF NOT EXISTS (SELECT 1 FROM dbo.StockCountSession WHERE SessionNumber = N'CNT-DEV-REVIEW')
        BEGIN
            DECLARE @ReviewId uniqueidentifier = NEWID();
            INSERT INTO dbo.StockCountSession (Id, SessionNumber, WarehouseId, Status, CountType, Notes, CreatedByUserId, CreatedAt, SubmittedByUserId, SubmittedAt)
            VALUES (@ReviewId, N'CNT-DEV-REVIEW', @WarehouseId, 'Submitted', 'SelectedProducts', N'Development demo session with matching & mismatching quantities awaiting review.', @ActorId, GETUTCDATE(), @ActorId, GETUTCDATE());

            INSERT INTO dbo.StockCountItem (Id, StockCountSessionId, ProductId, SystemQuantity, CountedQuantity, DiscrepancyQuantity, Notes)
            VALUES
                (NEWID(), @ReviewId, @Prod1, @Stock1, @Stock1, 0, N'Exact physical match'),
                (NEWID(), @ReviewId, @Prod2, @Stock2, CASE WHEN @Stock2 >= 2 THEN @Stock2 - 2 ELSE @Stock2 + 2 END, CASE WHEN @Stock2 >= 2 THEN -2 ELSE 2 END, N'Demo variance for reconciliation review');
        END;
    END;
END;

COMMIT TRAN;
SELECT SessionNumber, Status FROM dbo.StockCountSession WHERE SessionNumber IN (N'CNT-DEV-DRAFT', N'CNT-DEV-REVIEW');
