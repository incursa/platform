---
workbench:
  type: spec
  workItems: []
  codeRefs:
    - src/Incursa.Platform.Contracts/ContractId.cs
    - src/Incursa.Platform.Contracts/ContractVersion.cs
    - src/Incursa.Platform.Contracts/ContractVersionRange.cs
    - src/Incursa.Platform.Contracts/ContractCompatibility.cs
  pathHistory: []
  path: /docs/30-contracts/versioned-contract-compatibility.md
---

# Versioned contract compatibility

`Incursa.Platform.Contracts` is the provider-neutral authority for identifying a logical contract and evaluating whether a producer version is accepted by a consumer.

## Contract identity

A contract identifier names meaning, not a CLR type, file, endpoint, schema technology, or storage location. Its canonical form is lowercase dot-separated text. Each segment starts with an ASCII letter and may continue with ASCII letters, digits, or hyphens.

Examples:

- `incursa.tabular.validation-result`
- `incursa.platform.audit-envelope`

Identifiers are case-insensitive on input and have one lowercase canonical form.

## Contract versions

The initial authority supports stable semantic versions in `major.minor.patch` form. Prerelease and build metadata are deliberately outside the contract until their compatibility semantics are specified.

Changing a contract version communicates compatibility intent; it does not itself migrate stored data, transform a message, or select a serializer.

## Consumer support

Consumers declare supported versions with interval notation:

- `[1.0.0,2.0.0)` includes 1.0.0 and excludes 2.0.0.
- `[1.4.0,1.4.0]` accepts exactly 1.4.0.
- `(,2.0.0]` has no lower bound.
- `[1.0.0,)` has no upper bound.
- `*` has neither bound.

An interval must contain at least one version.

## Compatibility direction

Compatibility is always evaluated from a producer descriptor to a consumer support declaration:

1. The logical identifiers must match.
2. The producer version must be contained by the consumer range.

The result uses stable reason codes for a matching contract, an identifier mismatch, a producer below the minimum, or a producer above the maximum. It does not infer structural or behavioral compatibility from version numbers.

## Ownership boundaries

This contract does not make any transport, schema system, migration engine, storage provider, workflow host, or user interface authoritative. JSON Schema, Tabular, Generators, document processing, and Flow may carry or consume these values through adapters while retaining their own domain-specific responsibilities.
