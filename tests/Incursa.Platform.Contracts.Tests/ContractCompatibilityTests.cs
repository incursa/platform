// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Text.Json;

namespace Incursa.Platform.Contracts.Tests;

public sealed class ContractCompatibilityTests
{
    /// <summary>Contract identifiers canonicalize case and whitespace.</summary>
    /// <intent>Prove that equivalent identifier text has one stable wire form.</intent>
    /// <scenario>A mixed-case identifier with surrounding whitespace is parsed.</scenario>
    /// <behavior>The value is normalized to lowercase dot-separated text.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void ContractIdCanonicalizesText()
    {
        var id = ContractId.Parse("  Incursa.Tabular.Validation-Result  ");

        id.ToString().ShouldBe("incursa.tabular.validation-result");
        id.ShouldBe(new ContractId("incursa.tabular.validation-result"));
    }

    /// <summary>Contract identifiers reject malformed segment syntax.</summary>
    /// <intent>Keep identifiers unambiguous across transports and file systems.</intent>
    /// <scenario>Empty, numeric-leading, empty-segment, and unsupported-character values are parsed.</scenario>
    /// <behavior>Each malformed value is rejected without producing an identifier.</behavior>
    [Theory]
    [InlineData("")]
    [InlineData("1contract")]
    [InlineData("incursa..contract")]
    [InlineData("incursa.contract_name")]
    [Trait("Category", "Unit")]
    public void ContractIdRejectsMalformedText(string value)
    {
        ContractId.TryParse(value, out _).ShouldBeFalse();
    }

    /// <summary>Stable semantic contract versions round-trip.</summary>
    /// <intent>Provide deterministic version ordering and formatting.</intent>
    /// <scenario>Representative stable versions are parsed and compared.</scenario>
    /// <behavior>Formatting is canonical and semantic ordering is preserved.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void ContractVersionRoundTripsAndOrders()
    {
        var version = ContractVersion.Parse("12.3.45");

        version.ToString().ShouldBe("12.3.45");
        version.CompareTo(ContractVersion.Parse("12.4.0")).ShouldBeLessThan(0);
        version.CompareTo(ContractVersion.Parse("12.3.44")).ShouldBeGreaterThan(0);
    }

    /// <summary>Contract versions reject ambiguous or unstable forms.</summary>
    /// <intent>Limit the first contract-version authority to the stable semantic core.</intent>
    /// <scenario>Short, leading-zero, prerelease, and negative forms are parsed.</scenario>
    /// <behavior>Each unsupported form is rejected.</behavior>
    [Theory]
    [InlineData("1")]
    [InlineData("1.2")]
    [InlineData("01.2.3")]
    [InlineData("1.2.3-beta")]
    [InlineData("-1.2.3")]
    [Trait("Category", "Unit")]
    public void ContractVersionRejectsUnsupportedForms(string value)
    {
        ContractVersion.TryParse(value, out _).ShouldBeFalse();
    }

    /// <summary>Version ranges honor inclusive and exclusive boundaries.</summary>
    /// <intent>Make consumer support boundaries explicit.</intent>
    /// <scenario>A half-open range from 1.0.0 through, but not including, 2.0.0 is parsed.</scenario>
    /// <behavior>The lower boundary and interior are accepted while the upper boundary is rejected.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void VersionRangeHonorsBoundaries()
    {
        var range = ContractVersionRange.Parse("[1.0.0,2.0.0)");

        range.Contains(ContractVersion.Parse("1.0.0")).ShouldBeTrue();
        range.Contains(ContractVersion.Parse("1.9.9")).ShouldBeTrue();
        range.Contains(ContractVersion.Parse("2.0.0")).ShouldBeFalse();
        range.ToString().ShouldBe("[1.0.0,2.0.0)");
    }

    /// <summary>Empty and inverted ranges are rejected.</summary>
    /// <intent>Prevent consumer declarations that can never accept a version.</intent>
    /// <scenario>Inverted and exclusive single-point intervals are parsed.</scenario>
    /// <behavior>Both invalid ranges are rejected.</behavior>
    [Theory]
    [InlineData("[2.0.0,1.0.0]")]
    [InlineData("[1.0.0,1.0.0)")]
    [Trait("Category", "Unit")]
    public void VersionRangeRejectsEmptyIntervals(string value)
    {
        ContractVersionRange.TryParse(value, out _).ShouldBeFalse();
    }

    /// <summary>Compatibility is evaluated from producer to consumer.</summary>
    /// <intent>Prove the direction and stable reason codes of compatibility decisions.</intent>
    /// <scenario>Matching, mismatched, below-range, and above-range producer contracts are evaluated.</scenario>
    /// <behavior>Each decision returns the expected stable code.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CompatibilityReturnsStableReasonCodes()
    {
        var id = new ContractId("incursa.tabular.validation-result");
        var support = new ContractSupport(id, ContractVersionRange.Parse("[1.0.0,2.0.0)"));

        Evaluate(id, "1.2.0", support).Code.ShouldBe(ContractCompatibilityCode.Compatible);
        Evaluate(new ContractId("incursa.tabular.profile"), "1.2.0", support).Code.ShouldBe(ContractCompatibilityCode.ContractIdMismatch);
        Evaluate(id, "0.9.9", support).Code.ShouldBe(ContractCompatibilityCode.ProducerBelowMinimum);
        Evaluate(id, "2.0.0", support).Code.ShouldBe(ContractCompatibilityCode.ProducerAboveMaximum);
    }

    /// <summary>Contract primitives have canonical JSON string forms.</summary>
    /// <intent>Keep wire representations stable and independent of CLR property layout.</intent>
    /// <scenario>A descriptor and a support declaration are serialized and deserialized.</scenario>
    /// <behavior>Identifier, version, and range use canonical JSON strings and round-trip.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void JsonRoundTripsCanonicalStrings()
    {
        var descriptor = new ContractDescriptor(
            new ContractId("incursa.tabular.validation-result"),
            new ContractVersion(1, 2, 3));
        var support = new ContractSupport(
            descriptor.Id,
            ContractVersionRange.Parse("[1.0.0,2.0.0)"));

        var descriptorJson = JsonSerializer.Serialize(descriptor);
        var supportJson = JsonSerializer.Serialize(support);

        descriptorJson.ShouldContain("\"Id\":\"incursa.tabular.validation-result\"");
        descriptorJson.ShouldContain("\"Version\":\"1.2.3\"");
        supportJson.ShouldContain("\"Versions\":\"[1.0.0,2.0.0)\"");
        JsonSerializer.Deserialize<ContractDescriptor>(descriptorJson).ShouldBe(descriptor);
        JsonSerializer.Deserialize<ContractSupport>(supportJson).ShouldBe(support);
    }

    /// <summary>Malformed JSON contract primitives fail deterministically.</summary>
    /// <intent>Reject invalid wire values at the serialization boundary.</intent>
    /// <scenario>An invalid semantic version is deserialized as a contract version.</scenario>
    /// <behavior>A JSON exception is thrown.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void JsonRejectsMalformedVersion()
    {
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<ContractVersion>("\"1.2\""));
    }

    private static ContractCompatibilityResult Evaluate(ContractId id, string version, ContractSupport support)
    {
        return ContractCompatibility.Evaluate(
            new ContractDescriptor(id, ContractVersion.Parse(version)),
            support);
    }
}
