using Incursa.Platform.Caching;

namespace Incursa.Platform.Caching.Tests;

public sealed class ApplicationCacheProfileTests
{
    [Fact]
    public void NamespaceComposesStableProviderIndependentKeysAndTags()
    {
        ApplicationCacheProfile profile = new("orders", "production", "v2");

        profile.Namespace.Prefix.ShouldBe("INC:ORDERS:PRODUCTION:V2");
        profile.Namespace.CreateKey("customer-summary", "org_01", "customer_02")
            .ShouldBe("INC:ORDERS:PRODUCTION:V2:KEY:CUSTOMER-SUMMARY:org_01:customer_02");
        profile.Namespace.CreateTag("customer", "org_01")
            .ShouldBe("INC:ORDERS:PRODUCTION:V2:TAG:CUSTOMER:org_01");
    }

    [Theory]
    [InlineData("")]
    [InlineData("contains space")]
    [InlineData("contains:delimiter")]
    [InlineData("*")]
    public void NamespaceRejectsAmbiguousOrReservedComponents(string component)
    {
        ApplicationCacheProfile profile = new("orders", "test", "v1");

        Should.Throw<ArgumentException>(() => profile.Namespace.CreateKey("summary", component));
    }

    [Fact]
    public void ProfileRejectsUnboundedOrInvertedResourceDefaults()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ApplicationCacheProfile(
            "orders",
            "test",
            "v1",
            maximumPayloadBytes: 32 * 1024 * 1024));
        Should.Throw<ArgumentOutOfRangeException>(() => new ApplicationCacheProfile(
            "orders",
            "test",
            "v1",
            defaultExpiration: TimeSpan.FromMinutes(1),
            defaultLocalCacheExpiration: TimeSpan.FromMinutes(2)));
    }
}
