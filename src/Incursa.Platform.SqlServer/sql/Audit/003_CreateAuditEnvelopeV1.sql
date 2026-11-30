IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
    WHERE s.name = '$(SchemaName)' AND t.name = '$(AuditEnvelopesTable)'
)
BEGIN
    CREATE TABLE [$(SchemaName)].[$(AuditEnvelopesTable)]
    (
        EventId NVARCHAR(256) NOT NULL PRIMARY KEY,
        OccurredAtUtc DATETIMEOFFSET(3) NOT NULL,
        OrganizationId NVARCHAR(256) NOT NULL,
        EnvelopeJson NVARCHAR(MAX) NOT NULL
    );
    CREATE INDEX [IX_$(AuditEnvelopesTable)_Organization_Occurred]
        ON [$(SchemaName)].[$(AuditEnvelopesTable)] (OrganizationId, OccurredAtUtc DESC, EventId);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.tables t
    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
    WHERE s.name = '$(SchemaName)' AND t.name = '$(AuditProjectionIntentsTable)'
)
BEGIN
    CREATE TABLE [$(SchemaName)].[$(AuditProjectionIntentsTable)]
    (
        EventId NVARCHAR(256) NOT NULL,
        Sink NVARCHAR(160) NOT NULL,
        Status TINYINT NOT NULL,
        AttemptCount INT NOT NULL,
        CreatedAtUtc DATETIMEOFFSET(3) NOT NULL,
        AvailableAtUtc DATETIMEOFFSET(3) NOT NULL,
        LastError NVARCHAR(2048) NULL,
        CONSTRAINT [PK_$(AuditProjectionIntentsTable)] PRIMARY KEY (EventId, Sink),
        CONSTRAINT [FK_$(AuditProjectionIntentsTable)_Envelope] FOREIGN KEY (EventId)
            REFERENCES [$(SchemaName)].[$(AuditEnvelopesTable)] (EventId)
    );
    CREATE INDEX [IX_$(AuditProjectionIntentsTable)_Dispatch]
        ON [$(SchemaName)].[$(AuditProjectionIntentsTable)] (Status, AvailableAtUtc);
END
GO
