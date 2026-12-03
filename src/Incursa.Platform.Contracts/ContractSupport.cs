// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

/// <summary>Describes the contract versions accepted by a consumer.</summary>
/// <param name="Id">Logical contract identifier.</param>
/// <param name="Versions">Accepted versions.</param>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
public readonly record struct ContractSupport(ContractId Id, ContractVersionRange Versions);
