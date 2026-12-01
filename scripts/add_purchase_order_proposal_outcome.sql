-- Apply once to an existing inventory schema before enabling proposal approvals.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.PurchaseOrder', N'U') IS NULL
    THROW 51000, 'The target database has no PurchaseOrder table.', 1;

IF OBJECT_ID(N'dbo.PurchaseOrderProposalOutcome', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PurchaseOrderProposalOutcome (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_PurchaseOrderProposalOutcome PRIMARY KEY,
        Revision int NOT NULL,
        Cancelled bit NOT NULL,
        PurchaseOrderId uniqueidentifier NULL,
        EditFingerprint varchar(64) NULL,
        RevisionToken nvarchar(max) NULL,
        UpdatedAt datetimeoffset NOT NULL,
        CONSTRAINT CK_PurchaseOrderProposalOutcome_Revision CHECK (Revision >= 1),
        CONSTRAINT CK_PurchaseOrderProposalOutcome_State CHECK (Cancelled = 0 OR PurchaseOrderId IS NULL)
    );
END;

IF COL_LENGTH(N'dbo.PurchaseOrderProposalOutcome', N'EditFingerprint') IS NULL
    ALTER TABLE dbo.PurchaseOrderProposalOutcome ADD EditFingerprint varchar(64) NULL;
IF COL_LENGTH(N'dbo.PurchaseOrderProposalOutcome', N'RevisionToken') IS NULL
    ALTER TABLE dbo.PurchaseOrderProposalOutcome ADD RevisionToken nvarchar(max) NULL;

COMMIT TRANSACTION;

