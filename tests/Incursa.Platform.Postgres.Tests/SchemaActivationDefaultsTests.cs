namespace Incursa.Platform.Postgres.Tests;

using Microsoft.Extensions.Hosting;

public sealed class SchemaActivationDefaultsTests
{
    /// <summary>Provider runtime options do not opt into schema deployment.</summary>
    /// <intent>Protect the application-controlled migration boundary during the provider authority transfer.</intent>
    /// <scenario>Given newly constructed PostgreSQL provider option objects.</scenario>
    /// <behavior>Then every runtime schema-deployment flag is false.</behavior>
    [Fact]
    public void ProviderOptions_DefaultSchemaDeploymentOff()
    {
        Assert.False(new PostgresPlatformOptions { ConnectionString = "Host=localhost" }.EnableSchemaDeployment);
        Assert.False(new PostgresOutboxOptions { ConnectionString = "Host=localhost" }.EnableSchemaDeployment);
        Assert.False(new PostgresInboxOptions().EnableSchemaDeployment);
        Assert.False(new PostgresSchedulerOptions().EnableSchemaDeployment);
        Assert.False(new PostgresFanoutOptions { ConnectionString = "Host=localhost" }.EnableSchemaDeployment);
        Assert.False(new PostgresIdempotencyOptions().EnableSchemaDeployment);
        Assert.False(new PostgresSystemLeaseOptions().EnableSchemaDeployment);
        Assert.False(new PostgresOperationOptions { ConnectionString = "Host=localhost" }.EnableSchemaDeployment);
        Assert.False(new PostgresAuditOptions { ConnectionString = "Host=localhost" }.EnableSchemaDeployment);
    }

    /// <summary>Runtime schema deployment is limited to explicitly Development hosts.</summary>
    /// <intent>Prevent production runtime identities from activating provider DDL.</intent>
    /// <scenario>Given production, missing, and development environment names.</scenario>
    /// <behavior>Production and missing environments fail closed; Development is allowed for local use.</behavior>
    [Fact]
    public void RuntimeSchemaDeployment_FailsClosedOutsideDevelopment()
    {
        Assert.Throws<InvalidOperationException>(() => RuntimeSchemaDeploymentGuard.EnsureAllowed(Environments.Production));
        Assert.Throws<InvalidOperationException>(() => RuntimeSchemaDeploymentGuard.EnsureAllowed(null));
        RuntimeSchemaDeploymentGuard.EnsureAllowed(Environments.Development);
    }
}
