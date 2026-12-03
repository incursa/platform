// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

/// <summary>Contains the result of a directional producer-to-consumer compatibility evaluation.</summary>
/// <param name="Code">Stable compatibility code.</param>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
public readonly record struct ContractCompatibilityResult(ContractCompatibilityCode Code)
{
    /// <summary>Gets a value indicating whether the contracts are compatible.</summary>
    public bool IsCompatible => Code == ContractCompatibilityCode.Compatible;
}
