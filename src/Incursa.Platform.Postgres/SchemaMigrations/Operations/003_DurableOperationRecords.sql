CREATE TABLE IF NOT EXISTS "$SchemaName$"."$DurableOperationRecordsTable$" (
    "AuthorityScope" text NOT NULL,
    "OperationId" text NOT NULL,
    "FingerprintAlgorithm" text NOT NULL,
    "FingerprintValue" text NOT NULL,
    "Status" smallint NOT NULL,
    "AdmittedAtUtc" timestamptz NOT NULL,
    "UpdatedAtUtc" timestamptz NOT NULL,
    "OutcomeCode" text NULL,
    "OutcomeJson" text NULL,
    CONSTRAINT "PK_$DurableOperationRecordsTable$" PRIMARY KEY ("AuthorityScope", "OperationId")
);

CREATE INDEX IF NOT EXISTS "IX_$DurableOperationRecordsTable$_UpdatedAtUtc"
    ON "$SchemaName$"."$DurableOperationRecordsTable$" ("UpdatedAtUtc");
