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

using System.Globalization;
using System.Runtime.InteropServices;

namespace Incursa.Platform.Contracts;

/// <summary>
/// Represents the stable major, minor, and patch version of a logical contract.
/// </summary>
[JsonConverter(typeof(ContractVersionJsonConverter))]
[StructLayout(LayoutKind.Auto)]
public readonly record struct ContractVersion : IComparable<ContractVersion>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContractVersion"/> struct.
    /// </summary>
    /// <param name="major">Major version.</param>
    /// <param name="minor">Minor version.</param>
    /// <param name="patch">Patch version.</param>
    public ContractVersion(int major, int minor, int patch)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(major);
        ArgumentOutOfRangeException.ThrowIfNegative(minor);
        ArgumentOutOfRangeException.ThrowIfNegative(patch);
        Major = major;
        Minor = minor;
        Patch = patch;
    }

    /// <summary>Gets the major version.</summary>
    public int Major { get; }

    /// <summary>Gets the minor version.</summary>
    public int Minor { get; }

    /// <summary>Gets the patch version.</summary>
    public int Patch { get; }

    /// <summary>Parses a stable semantic contract version.</summary>
    /// <param name="value">Value to parse.</param>
    /// <returns>The parsed version.</returns>
    /// <exception cref="FormatException">Thrown when the value is invalid.</exception>
    public static ContractVersion Parse(string value)
    {
        if (!TryParse(value, out var version))
        {
            throw new FormatException("Contract versions must use the stable major.minor.patch form.");
        }

        return version;
    }

    /// <summary>Attempts to parse a stable semantic contract version.</summary>
    /// <param name="value">Value to parse.</param>
    /// <param name="version">Parsed version.</param>
    /// <returns><see langword="true"/> when parsing succeeds.</returns>
    public static bool TryParse(string? value, out ContractVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var parts = value.Trim().Split('.');
        if (parts.Length != 3
            || !TryParsePart(parts[0], out var major)
            || !TryParsePart(parts[1], out var minor)
            || !TryParsePart(parts[2], out var patch))
        {
            return false;
        }

        version = new ContractVersion(major, minor, patch);
        return true;
    }

    /// <inheritdoc />
    public int CompareTo(ContractVersion other)
    {
        var majorComparison = Major.CompareTo(other.Major);
        if (majorComparison != 0)
        {
            return majorComparison;
        }

        var minorComparison = Minor.CompareTo(other.Minor);
        return minorComparison != 0 ? minorComparison : Patch.CompareTo(other.Patch);
    }

    /// <summary>Determines whether the left version precedes the right version.</summary>
    public static bool operator <(ContractVersion left, ContractVersion right) => left.CompareTo(right) < 0;

    /// <summary>Determines whether the left version follows the right version.</summary>
    public static bool operator >(ContractVersion left, ContractVersion right) => left.CompareTo(right) > 0;

    /// <summary>Determines whether the left version does not follow the right version.</summary>
    public static bool operator <=(ContractVersion left, ContractVersion right) => left.CompareTo(right) <= 0;

    /// <summary>Determines whether the left version does not precede the right version.</summary>
    public static bool operator >=(ContractVersion left, ContractVersion right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"{Major}.{Minor}.{Patch}");

    private static bool TryParsePart(string value, out int part)
    {
        part = default;
        return value.Length > 0
            && (value.Length == 1 || value[0] != '0')
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out part);
    }
}
