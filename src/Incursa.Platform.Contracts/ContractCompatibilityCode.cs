// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

/// <summary>Identifies a stable compatibility decision.</summary>
public enum ContractCompatibilityCode
{
    /// <summary>The producer contract is accepted by the consumer.</summary>
    Compatible = 0,

    /// <summary>The producer and consumer refer to different logical contracts.</summary>
    ContractIdMismatch = 1,

    /// <summary>The producer version is below the consumer's lower bound.</summary>
    ProducerBelowMinimum = 2,

    /// <summary>The producer version is above the consumer's upper bound.</summary>
    ProducerAboveMaximum = 3,
}
