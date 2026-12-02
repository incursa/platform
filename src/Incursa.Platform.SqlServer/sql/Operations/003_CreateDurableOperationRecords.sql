IF NOT EXISTS (
    SELECT 1
    FROM sys.tables t
    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
    WHERE s.name = '$(SchemaName)' AND t.name = '$(DurableOperationRecordsTable)'
)
BEGIN
    CREATE TABLE [$(SchemaName)].[$(DurableOperationRecordsTable)]
    (
        AuthorityScope NVARCHAR(256) NOT NULL,
        OperationId NVARCHAR(256) NOT NULL,
        FingerprintAlgorithm NVARCHAR(160) NOT NULL,
        FingerprintValue NVARCHAR(512) NOT NULL,
        Status TINYINT NOT NULL,
        AdmittedAtUtc DATETIMEOFFSET(3) NOT NULL,
        UpdatedAtUtc DATETIMEOFFSET(3) NOT NULL,
        OutcomeCode NVARCHAR(160) NULL,
        OutcomeJson NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_$(DurableOperationRecordsTable)] PRIMARY KEY (AuthorityScope, OperationId)
    );

    CREATE INDEX [IX_$(DurableOperationRecordsTable)_UpdatedAtUtc]
        ON [$(SchemaName)].[$(DurableOperationRecordsTable)] (UpdatedAtUtc);
END
GO
