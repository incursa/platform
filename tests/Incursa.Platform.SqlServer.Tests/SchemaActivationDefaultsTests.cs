namespace Incursa.Platform.Tests;

public sealed class SchemaActivationDefaultsTests
{
    /// <summary>Provider runtime options do not opt into schema deployment.</summary>
    /// <intent>Protect the application-controlled migration boundary during the provider authority transfer.</intent>
    /// <scenario>Given newly constructed SQL Server provider option objects.</scenario>
    /// <behavior>Then every runtime schema-deployment flag is false.</behavior>
    [Fact]
    public void ProviderOptions_DefaultSchemaDeploymentOff()
    {
        Assert.False(new SqlPlatformOptions { ConnectionString = "Server=localhost" }.EnableSchemaDeployment);
        Assert.False(new SqlOutboxOptions { ConnectionString = "Server=localhost" }.EnableSchemaDeployment);
        Assert.False(new SqlInboxOptions().EnableSchemaDeployment);
        Assert.False(new SqlSchedulerOptions().EnableSchemaDeployment);
        Assert.False(new SqlFanoutOptions { ConnectionString = "Server=localhost" }.EnableSchemaDeployment);
        Assert.False(new SqlIdempotencyOptions().EnableSchemaDeployment);
        Assert.False(new SystemLeaseOptions().EnableSchemaDeployment);
    }
}
