namespace Incursa.Platform.Tests;

using Microsoft.Extensions.Hosting;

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
