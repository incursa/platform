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

using System.Data.Common;
using System.Globalization;
using System.Text.Json;

#pragma warning disable MA0048 // Cohesive audit-envelope transaction contracts are kept together.

namespace Incursa.Platform.Audit;

/// <summary>
/// A validated, serialized <c>incursa.audit.v1</c> authoritative audit envelope.
/// </summary>
public sealed record AuditEnvelopeV1
{
    private AuditEnvelopeV1(
        string eventId,
        DateTimeOffset occurredAtUtc,
        DateTimeOffset recordedAtUtc,
        string organizationId,
        string envelopeJson)
    {
        EventId = eventId;
        OccurredAtUtc = occurredAtUtc;
        RecordedAtUtc = recordedAtUtc;
        OrganizationId = organizationId;
        EnvelopeJson = envelopeJson;
    }

    /// <summary>Gets the immutable global event identifier.</summary>
    public string EventId { get; }

    /// <summary>Gets the audited action timestamp.</summary>
    public DateTimeOffset OccurredAtUtc { get; }

    /// <summary>Gets the timestamp when the local authority accepted the event.</summary>
    public DateTimeOffset RecordedAtUtc { get; }

    /// <summary>Gets the canonical product organization identifier.</summary>
    public string OrganizationId { get; }

    /// <summary>Gets the validated envelope JSON retained by the local authority.</summary>
    public string EnvelopeJson { get; }

    /// <summary>
    /// Parses and validates the accepted <c>incursa.audit.v1</c> envelope shape.
    /// </summary>
    public static AuditEnvelopeV1 Parse(string envelopeJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(envelopeJson);
        using var document = JsonDocument.Parse(envelopeJson);
        var root = document.RootElement;
        RequireObject(root, "envelope");

        var schemaVersion = RequireString(root, "schemaVersion", 32);
        if (!StringComparer.Ordinal.Equals(schemaVersion, "incursa.audit.v1"))
        {
            throw new ArgumentException("schemaVersion must be 'incursa.audit.v1'.", nameof(envelopeJson));
        }

        var eventId = RequireIdentifier(root, "eventId");
        var occurredAt = RequireString(root, "occurredAtUtc", 64);
        if (!DateTimeOffset.TryParse(occurredAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var occurredAtUtc))
        {
            throw new ArgumentException("occurredAtUtc must be an ISO 8601 timestamp.", nameof(envelopeJson));
        }

        RequireString(root, "summary", 512);
        RequireNamedObject(root, "actor", ["type", "id"]);
        var organization = RequireNamedObject(root, "organization", ["id"]);
        var organizationId = RequireIdentifier(organization, "id");
        RequireNamedObject(root, "product", ["id", "environment"]);
        RequireNamedObject(root, "action", ["name", "version"]);
        ValidateTargets(root);
        RequireNamedObject(root, "outcome", ["status"]);
        RequireNamedObject(root, "correlation", ["correlationId"]);
        var recordedAtUtc = ValidateProvenance(root);
        RequireNamedObject(root, "sensitivity", ["classification", "containsPersonalData", "redactionPolicy"]);
        RequireNamedObject(root, "visibility", ["audience", "exportable"]);
        RequireNamedObject(root, "governance", ["retentionPolicy", "deletionPolicy", "exportPolicy", "incidentAccessPolicy"]);
        ValidateAttributes(root);

        return new AuditEnvelopeV1(eventId, occurredAtUtc, recordedAtUtc, organizationId, root.GetRawText());
    }

    private static void ValidateTargets(JsonElement root)
    {
        if (!root.TryGetProperty("targets", out var targets) || targets.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException("targets must be an array.", nameof(root));
        }

        var count = 0;
        var hasPrimary = false;
        foreach (var target in targets.EnumerateArray())
        {
            count++;
            RequireObject(target, "target");
            RequireString(target, "type", 160);
            RequireIdentifier(target, "id");
            hasPrimary |= StringComparer.Ordinal.Equals(RequireString(target, "role", 32), "primary");
        }

        if (count is < 1 or > 32 || !hasPrimary)
        {
            throw new ArgumentException("targets must contain 1-32 entries and at least one primary target.", nameof(root));
        }
    }

    private static DateTimeOffset ValidateProvenance(JsonElement root)
    {
        var provenance = RequireNamedObject(root, "provenance", ["producer", "authorityKind", "authorityStore", "recordedAtUtc"]);
        if (!StringComparer.Ordinal.Equals(RequireString(provenance, "authorityKind", 64), "local-audit-store"))
        {
            throw new ArgumentException("provenance.authorityKind must be 'local-audit-store'.", nameof(root));
        }

        var recordedAt = RequireString(provenance, "recordedAtUtc", 64);
        if (!DateTimeOffset.TryParse(recordedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var recordedAtUtc))
        {
            throw new ArgumentException("provenance.recordedAtUtc must be an ISO 8601 timestamp.", nameof(root));
        }

        return recordedAtUtc;
    }

    private static void ValidateAttributes(JsonElement root)
    {
        if (!root.TryGetProperty("attributes", out var attributes) || attributes.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("attributes must be an object.", nameof(root));
        }

        var count = 0;
        foreach (var attribute in attributes.EnumerateObject())
        {
            count++;
            if (attribute.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            {
                throw new ArgumentException("attributes values must be scalar.", nameof(root));
            }
        }

        if (count > 64)
        {
            throw new ArgumentException("attributes cannot contain more than 64 properties.", nameof(root));
        }
    }

    private static JsonElement RequireNamedObject(JsonElement root, string propertyName, IReadOnlyCollection<string> required)
    {
        if (!root.TryGetProperty(propertyName, out var value))
        {
            throw new ArgumentException($"{propertyName} is required.", nameof(root));
        }

        RequireObject(value, propertyName);
        foreach (var requiredProperty in required)
        {
            if (!value.TryGetProperty(requiredProperty, out _))
            {
                throw new ArgumentException($"{propertyName}.{requiredProperty} is required.", nameof(root));
            }
        }

        return value;
    }

    private static void RequireObject(JsonElement value, string name)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException($"{name} must be an object.", nameof(value));
        }
    }

    private static string RequireIdentifier(JsonElement root, string propertyName)
    {
        var value = RequireString(root, propertyName, 256);
        if (!char.IsAsciiLetterOrDigit(value[0]) || value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not ('.' or '_' or ':' or '/' or '-')))
        {
            throw new ArgumentException($"{propertyName} is not a valid identifier.", nameof(root));
        }

        return value;
    }

    private static string RequireString(JsonElement root, string propertyName, int maximumLength)
    {
        if (!root.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"{propertyName} must be a string.", nameof(root));
        }

        var value = property.GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength)
        {
            throw new ArgumentException($"{propertyName} must contain 1-{maximumLength} characters.", nameof(root));
        }

        return value;
    }
}

/// <summary>
/// Requests durable, retryable projection of an authoritative local audit envelope.
/// </summary>
public sealed record AuditProjectionIntent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AuditProjectionIntent"/> record.
    /// </summary>
    public AuditProjectionIntent(string sink)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sink);
        Sink = sink.Trim();
    }

    /// <summary>Gets the application-defined projection sink name.</summary>
    public string Sink { get; }
}

/// <summary>
/// Writes authoritative local audit evidence inside an application-owned transaction.
/// </summary>
/// <remarks>
/// Implementations must not commit, roll back, or dispose the supplied transaction. The caller remains responsible
/// for authorization, product mutation, governance policies, and any provider-specific projection adapter.
/// </remarks>
public interface ITransactionEnlistableAuditWriter
{
    /// <summary>
    /// Writes the authoritative envelope and optional durable projection intent.
    /// </summary>
    Task WriteAsync(
        DbConnection connection,
        DbTransaction transaction,
        AuditEnvelopeV1 envelope,
        AuditProjectionIntent? projectionIntent = null,
        CancellationToken cancellationToken = default);
}

#pragma warning restore MA0048
