// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

/// <summary>Describes a contract produced by a component.</summary>
/// <param name="Id">Logical contract identifier.</param>
/// <param name="Version">Produced contract version.</param>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
public readonly record struct ContractDescriptor(ContractId Id, ContractVersion Version);
