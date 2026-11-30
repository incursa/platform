CREATE TABLE IF NOT EXISTS "$SchemaName$"."$AuditEnvelopesTable$" (
    "EventId" text NOT NULL,
    "OccurredAtUtc" timestamptz NOT NULL,
    "OrganizationId" text NOT NULL,
    "EnvelopeJson" text NOT NULL,
    CONSTRAINT "PK_$AuditEnvelopesTable$" PRIMARY KEY ("EventId")
);

CREATE INDEX IF NOT EXISTS "IX_$AuditEnvelopesTable$_Organization_Occurred"
    ON "$SchemaName$"."$AuditEnvelopesTable$" ("OrganizationId", "OccurredAtUtc" DESC, "EventId");

CREATE TABLE IF NOT EXISTS "$SchemaName$"."$AuditProjectionIntentsTable$" (
    "EventId" text NOT NULL,
    "Sink" text NOT NULL,
    "Status" smallint NOT NULL,
    "AttemptCount" integer NOT NULL,
    "CreatedAtUtc" timestamptz NOT NULL,
    "AvailableAtUtc" timestamptz NOT NULL,
    "LastError" text NULL,
    CONSTRAINT "PK_$AuditProjectionIntentsTable$" PRIMARY KEY ("EventId", "Sink"),
    CONSTRAINT "FK_$AuditProjectionIntentsTable$_Envelope" FOREIGN KEY ("EventId")
        REFERENCES "$SchemaName$"."$AuditEnvelopesTable$" ("EventId")
);

CREATE INDEX IF NOT EXISTS "IX_$AuditProjectionIntentsTable$_Dispatch"
    ON "$SchemaName$"."$AuditProjectionIntentsTable$" ("Status", "AvailableAtUtc");
