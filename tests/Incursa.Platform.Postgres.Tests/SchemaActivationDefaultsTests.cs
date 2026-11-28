namespace Incursa.Platform.Postgres.Tests;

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
}
