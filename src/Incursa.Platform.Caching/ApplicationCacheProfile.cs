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
/// Defines bounded defaults and an application-owned namespace for standard .NET caching.
/// </summary>
public sealed class ApplicationCacheProfile
{
    private const int MinimumMaximumKeyLength = 64;
    private const int MaximumMaximumKeyLength = 1024;
    private const int MinimumMaximumPayloadBytes = 1024;
    private const int MaximumMaximumPayloadBytes = 16 * 1024 * 1024;
    private static readonly TimeSpan MaximumDefaultExpiration = TimeSpan.FromDays(1);

    /// <summary>
    /// Initializes a new bounded application cache profile.
    /// </summary>
    /// <param name="applicationName">Stable application or service name.</param>
    /// <param name="environmentName">Stable deployment-environment name.</param>
    /// <param name="schemaVersion">Application-owned cache schema version.</param>
    /// <param name="maximumKeyLength">Maximum composed key length.</param>
    /// <param name="maximumPayloadBytes">Maximum serialized payload size.</param>
    /// <param name="defaultExpiration">Default distributed-cache expiration.</param>
    /// <param name="defaultLocalCacheExpiration">Default process-local expiration.</param>
    public ApplicationCacheProfile(
        string applicationName,
        string environmentName,
        string schemaVersion,
        int maximumKeyLength = 256,
        int maximumPayloadBytes = 256 * 1024,
        TimeSpan? defaultExpiration = null,
        TimeSpan? defaultLocalCacheExpiration = null)
    {
        MaximumKeyLength = ValidateMaximumKeyLength(maximumKeyLength);
        MaximumPayloadBytes = ValidateMaximumPayloadBytes(maximumPayloadBytes);
        DefaultExpiration = defaultExpiration ?? TimeSpan.FromMinutes(5);
        DefaultLocalCacheExpiration = defaultLocalCacheExpiration ?? TimeSpan.FromSeconds(30);
        ValidateExpirations(DefaultExpiration, DefaultLocalCacheExpiration);

        Namespace = new ApplicationCacheNamespace(
            applicationName,
            environmentName,
            schemaVersion,
            MaximumKeyLength);
    }

    /// <summary>Gets the maximum composed cache-key length.</summary>
    public int MaximumKeyLength { get; }

    /// <summary>Gets the maximum serialized payload size.</summary>
    public int MaximumPayloadBytes { get; }

    /// <summary>Gets the default distributed-cache expiration.</summary>
    public TimeSpan DefaultExpiration { get; }

    /// <summary>Gets the default process-local expiration.</summary>
    public TimeSpan DefaultLocalCacheExpiration { get; }

    /// <summary>Gets the application-owned key and tag namespace.</summary>
    public ApplicationCacheNamespace Namespace { get; }

    private static int ValidateMaximumKeyLength(int value)
    {
        if (value is < MinimumMaximumKeyLength or > MaximumMaximumKeyLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                $"Maximum key length must be {MinimumMaximumKeyLength}-{MaximumMaximumKeyLength} characters.");
        }

        return value;
    }

    private static int ValidateMaximumPayloadBytes(int value)
    {
        if (value is < MinimumMaximumPayloadBytes or > MaximumMaximumPayloadBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                $"Maximum payload size must be {MinimumMaximumPayloadBytes}-{MaximumMaximumPayloadBytes} bytes.");
        }

        return value;
    }

    private static void ValidateExpirations(TimeSpan expiration, TimeSpan localExpiration)
    {
        if (expiration <= TimeSpan.Zero || expiration > MaximumDefaultExpiration)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expiration),
                expiration,
                "Default expiration must be positive and no longer than one day.");
        }

        if (localExpiration <= TimeSpan.Zero || localExpiration > expiration)
        {
            throw new ArgumentOutOfRangeException(
                nameof(localExpiration),
                localExpiration,
                "Local expiration must be positive and no longer than the distributed expiration.");
        }
    }
}
