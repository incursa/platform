// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0.

using Incursa.Platform.Audit;
using Incursa.Platform.Operations;
using Microsoft.Extensions.Options;

namespace Incursa.Platform.Tests;

[Trait("Category", "Unit")]
public sealed class PostgresTransactionNullValidationTests
{
    /// <summary>When the audit transaction is null, then validation fails before provider checks.</summary>
    /// <intent>Keep the public null-transaction contract explicit and independent of database I/O.</intent>
    /// <scenario>Call the PostgreSQL audit writer with null connection, transaction, and envelope arguments.</scenario>
    /// <behavior>ArgumentNullException names transaction before connection or envelope validation occurs.</behavior>
    [Fact]
    public async Task WriteAsync_NullTransaction_ThrowsBeforeProviderValidation()
    {
        var writer = new PostgresTransactionEnlistableAuditWriter(
            Options.Create(new PostgresAuditOptions { ConnectionString = string.Empty }));

        var exception = await Should.ThrowAsync<ArgumentNullException>(
            () => writer.WriteAsync(null!, null!, null!));

        exception.ParamName.ShouldBe("transaction");
    }

    /// <summary>When the admission transaction is null, then validation fails before provider checks.</summary>
    /// <intent>Keep durable-operation admission from reaching provider validation or I/O without a transaction.</intent>
    /// <scenario>Call PostgreSQL operation admission with null connection, transaction, key, and fingerprint arguments.</scenario>
    /// <behavior>ArgumentNullException names transaction before other invalid arguments are inspected.</behavior>
    [Fact]
    public async Task AdmitAsync_NullTransaction_ThrowsBeforeProviderValidation()
    {
        var store = CreateOperationStore();

        var exception = await Should.ThrowAsync<ArgumentNullException>(
            () => store.AdmitAsync(null!, null!, null!, null!, default));

        exception.ParamName.ShouldBe("transaction");
    }

    /// <summary>When the outcome transaction is null, then validation fails before provider checks.</summary>
    /// <intent>Keep durable outcome recording from reaching provider validation or I/O without a transaction.</intent>
    /// <scenario>Call PostgreSQL outcome recording with all reference arguments null.</scenario>
    /// <behavior>ArgumentNullException names transaction before other invalid arguments are inspected.</behavior>
    [Fact]
    public async Task RecordOutcomeAsync_NullTransaction_ThrowsBeforeProviderValidation()
    {
        var store = CreateOperationStore();

        var exception = await Should.ThrowAsync<ArgumentNullException>(
            () => store.RecordOutcomeAsync(null!, null!, null!, null!, null!, default));

        exception.ParamName.ShouldBe("transaction");
    }

    /// <summary>When the read transaction is null, then validation fails before provider checks.</summary>
    /// <intent>Keep durable-operation reads from reaching provider validation or I/O without a transaction.</intent>
    /// <scenario>Call the PostgreSQL operation reader with null connection, transaction, and key arguments.</scenario>
    /// <behavior>ArgumentNullException names transaction before other invalid arguments are inspected.</behavior>
    [Fact]
    public async Task ReadAsync_NullTransaction_ThrowsBeforeProviderValidation()
    {
        var store = CreateOperationStore();

        var exception = await Should.ThrowAsync<ArgumentNullException>(
            () => store.ReadAsync(null!, null!, null!));

        exception.ParamName.ShouldBe("transaction");
    }

    private static PostgresDurableOperationStore CreateOperationStore() =>
        new(Options.Create(new PostgresOperationOptions { ConnectionString = string.Empty }));
}
