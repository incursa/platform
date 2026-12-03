// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

using System.Globalization;

namespace Incursa.Platform.Provenance;

/// <summary>Identifies the optimistic-concurrency revision of an evidence chain.</summary>
public readonly record struct ProvenanceRevision
{
    /// <summary>Initializes a new revision.</summary>
    /// <param name="value">Zero-based revision value.</param>
    public ProvenanceRevision(long value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        Value = value;
    }

    /// <summary>Gets the zero-based revision value.</summary>
    public long Value { get; }

    /// <summary>Gets the next revision.</summary>
    /// <returns>The immediately following revision.</returns>
    public ProvenanceRevision Next()
    {
        return new ProvenanceRevision(checked(Value + 1));
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value.ToString(CultureInfo.InvariantCulture);
    }
}
