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

namespace Incursa.Platform.Contracts;

/// <summary>
/// Declares the stable contract versions supported by a consumer.
/// </summary>
[JsonConverter(typeof(ContractVersionRangeJsonConverter))]
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
public readonly record struct ContractVersionRange
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContractVersionRange"/> struct.
    /// </summary>
    /// <param name="minimum">Optional minimum version.</param>
    /// <param name="includeMinimum">Whether the minimum is included.</param>
    /// <param name="maximum">Optional maximum version.</param>
    /// <param name="includeMaximum">Whether the maximum is included.</param>
    public ContractVersionRange(
        ContractVersion? minimum,
        bool includeMinimum,
        ContractVersion? maximum,
        bool includeMaximum)
    {
        if (minimum is not null && maximum is not null)
        {
            var comparison = minimum.Value.CompareTo(maximum.Value);
            if (comparison > 0 || (comparison == 0 && (!includeMinimum || !includeMaximum)))
            {
                throw new ArgumentException("A contract version range must contain at least one version.", nameof(minimum));
            }
        }

        Minimum = minimum;
        IncludeMinimum = minimum is not null && includeMinimum;
        Maximum = maximum;
        IncludeMaximum = maximum is not null && includeMaximum;
    }

    /// <summary>Gets an unbounded version range.</summary>
    public static ContractVersionRange Any { get; } = new(null, false, null, false);

    /// <summary>Gets the optional minimum version.</summary>
    public ContractVersion? Minimum { get; }

    /// <summary>Gets a value indicating whether the minimum is included.</summary>
    public bool IncludeMinimum { get; }

    /// <summary>Gets the optional maximum version.</summary>
    public ContractVersion? Maximum { get; }

    /// <summary>Gets a value indicating whether the maximum is included.</summary>
    public bool IncludeMaximum { get; }

    /// <summary>Creates a range that contains exactly one version.</summary>
    /// <param name="version">Supported version.</param>
    /// <returns>An exact range.</returns>
    public static ContractVersionRange Exact(ContractVersion version) => new(version, true, version, true);

    /// <summary>Determines whether the supplied version is supported.</summary>
    /// <param name="version">Version to evaluate.</param>
    /// <returns><see langword="true"/> when the version is contained by this range.</returns>
    public bool Contains(ContractVersion version)
    {
        if (Minimum is { } minimum)
        {
            var comparison = version.CompareTo(minimum);
            if (comparison < 0 || (comparison == 0 && !IncludeMinimum))
            {
                return false;
            }
        }

        if (Maximum is { } maximum)
        {
            var comparison = version.CompareTo(maximum);
            if (comparison > 0 || (comparison == 0 && !IncludeMaximum))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Parses a canonical contract version range.</summary>
    /// <param name="value">Value to parse.</param>
    /// <returns>The parsed range.</returns>
    /// <exception cref="FormatException">Thrown when the value is invalid.</exception>
    public static ContractVersionRange Parse(string value)
    {
        if (!TryParse(value, out var range))
        {
            throw new FormatException("Contract version ranges must use interval notation such as [1.0.0,2.0.0) or *.");
        }

        return range;
    }

    /// <summary>Attempts to parse a canonical contract version range.</summary>
    /// <param name="value">Value to parse.</param>
    /// <param name="range">Parsed range.</param>
    /// <returns><see langword="true"/> when parsing succeeds.</returns>
    public static bool TryParse(string? value, out ContractVersionRange range)
    {
        range = default;
        if (string.Equals(value?.Trim(), "*", StringComparison.Ordinal))
        {
            range = Any;
            return true;
        }

        var candidate = value?.Trim();
        if (candidate is null || candidate.Length < 3 || candidate.Count(character => character == ',') != 1)
        {
            return false;
        }

        var includeMinimum = candidate[0] == '[';
        var includeMaximum = candidate[^1] == ']';
        if ((!includeMinimum && candidate[0] != '(') || (!includeMaximum && candidate[^1] != ')'))
        {
            return false;
        }

        var bounds = candidate[1..^1].Split(',');
        var hasMinimum = ContractVersion.TryParse(bounds[0], out var minimum);
        var hasMaximum = ContractVersion.TryParse(bounds[1], out var maximum);
        if ((bounds[0].Length > 0 && !hasMinimum) || (bounds[1].Length > 0 && !hasMaximum))
        {
            return false;
        }

        try
        {
            range = new ContractVersionRange(
                hasMinimum ? minimum : null,
                includeMinimum,
                hasMaximum ? maximum : null,
                includeMaximum);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        if (Minimum is null && Maximum is null)
        {
            return "*";
        }

        var opening = IncludeMinimum ? '[' : '(';
        var closing = IncludeMaximum ? ']' : ')';
        return $"{opening}{Minimum?.ToString()},{Maximum?.ToString()}{closing}";
    }
}
