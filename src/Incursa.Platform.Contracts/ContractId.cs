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
/// Identifies a logical contract independently of its CLR type or transport encoding.
/// </summary>
[JsonConverter(typeof(ContractIdJsonConverter))]
public readonly record struct ContractId
{
    private const int MaximumLength = 128;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContractId"/> struct.
    /// </summary>
    /// <param name="value">Contract identifier to canonicalize.</param>
    /// <exception cref="ArgumentException">Thrown when the identifier is invalid.</exception>
    public ContractId(string value)
    {
        if (!TryNormalize(value, out var normalized))
        {
            throw new ArgumentException("Contract identifiers must contain lowercase dot-separated segments that start with a letter.", nameof(value));
        }

        Value = normalized;
    }

    /// <summary>
    /// Gets the canonical contract identifier.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Parses a contract identifier.
    /// </summary>
    /// <param name="value">Value to parse.</param>
    /// <returns>The parsed identifier.</returns>
    /// <exception cref="FormatException">Thrown when the value is invalid.</exception>
    public static ContractId Parse(string value)
    {
        if (!TryParse(value, out var id))
        {
            throw new FormatException("The contract identifier is invalid.");
        }

        return id;
    }

    /// <summary>
    /// Attempts to parse a contract identifier.
    /// </summary>
    /// <param name="value">Value to parse.</param>
    /// <param name="id">Parsed identifier.</param>
    /// <returns><see langword="true"/> when parsing succeeds.</returns>
    public static bool TryParse(string? value, out ContractId id)
    {
        if (!TryNormalize(value, out var normalized))
        {
            id = default;
            return false;
        }

        id = new ContractId(normalized);
        return true;
    }

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;

    private static bool TryNormalize(string? value, [NotNullWhen(true)] out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim().ToLowerInvariant();
        if (candidate.Length > MaximumLength)
        {
            return false;
        }

        var atSegmentStart = true;
        foreach (var character in candidate)
        {
            if (atSegmentStart)
            {
                if (character is < 'a' or > 'z')
                {
                    return false;
                }

                atSegmentStart = false;
                continue;
            }

            if (character == '.')
            {
                atSegmentStart = true;
                continue;
            }

            if ((character is < 'a' or > 'z') && (character is < '0' or > '9') && character != '-')
            {
                return false;
            }
        }

        if (atSegmentStart)
        {
            return false;
        }

        normalized = candidate;
        return true;
    }
}
