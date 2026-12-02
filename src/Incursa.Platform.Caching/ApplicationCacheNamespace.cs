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

namespace Incursa.Platform.Caching;

/// <summary>
/// Composes provider-independent keys and tags inside an explicit application-owned namespace.
/// </summary>
public sealed class ApplicationCacheNamespace
{
    private const int MaximumComponentLength = 128;
    private readonly int maximumKeyLength;
    private readonly string prefix;

    internal ApplicationCacheNamespace(
        string applicationName,
        string environmentName,
        string schemaVersion,
        int maximumKeyLength)
    {
        prefix = string.Join(
            ':',
            "INC",
            ValidateComponent(applicationName, nameof(applicationName), true),
            ValidateComponent(environmentName, nameof(environmentName), true),
            ValidateComponent(schemaVersion, nameof(schemaVersion), true));
        this.maximumKeyLength = maximumKeyLength;
    }

    /// <summary>Gets the stable namespace prefix.</summary>
    public string Prefix => prefix;

    /// <summary>
    /// Creates a cache key from an application-owned purpose and opaque identity segments.
    /// </summary>
    public string CreateKey(string purpose, params string[] identitySegments)
    {
        ArgumentNullException.ThrowIfNull(identitySegments);
        if (identitySegments.Length == 0)
        {
            throw new ArgumentException("At least one identity segment is required.", nameof(identitySegments));
        }

        return Compose("KEY", purpose, identitySegments);
    }

    /// <summary>
    /// Creates a logical invalidation tag. Tag invalidation remains subject to the selected cache provider semantics.
    /// </summary>
    public string CreateTag(string purpose, params string[] scopeSegments)
    {
        ArgumentNullException.ThrowIfNull(scopeSegments);
        return Compose("TAG", purpose, scopeSegments);
    }

    private string Compose(string kind, string purpose, IReadOnlyList<string> segments)
    {
        var components = new string[segments.Count + 3];
        components[0] = prefix;
        components[1] = kind;
        components[2] = ValidateComponent(purpose, nameof(purpose), true);
        for (var index = 0; index < segments.Count; index++)
        {
            components[index + 3] = ValidateComponent(segments[index], $"segments[{index}]", false);
        }

        var value = string.Join(':', components);
        if (value.Length > maximumKeyLength)
        {
            throw new ArgumentException(
                $"The composed cache coordinate exceeds the {maximumKeyLength}-character profile limit.",
                nameof(segments));
        }

        return value;
    }

    private static string ValidateComponent(string value, string parameterName, bool normalize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var trimmed = value.Trim();
        if (trimmed.Length > MaximumComponentLength || trimmed.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not ('.' or '_' or '-')))
        {
            throw new ArgumentException(
                $"{parameterName} must contain 1-{MaximumComponentLength} ASCII letters, digits, '.', '_' or '-'.",
                parameterName);
        }

        return normalize ? trimmed.ToUpperInvariant() : trimmed;
    }
}
