# Incursa.Platform.Contracts

`Incursa.Platform.Contracts` provides provider-neutral primitives for naming a logical contract, assigning it a stable semantic version, declaring the versions a consumer supports, and evaluating producer-to-consumer compatibility.

The package is transport and storage neutral. It does not make JSON Schema, Protobuf, Avro, database migrations, or Flow authoritative. Those systems can carry or consume the contract metadata without owning its meaning.

## Canonical forms

- Contract identifiers use lowercase dot-separated segments, such as `incursa.tabular.validation-result`.
- Contract versions use the stable semantic-version core form `major.minor.patch`.
- Supported ranges use mathematical interval notation, such as `[1.0.0,2.0.0)`; `*` accepts every stable version.

Compatibility is directional: a producer's contract descriptor is evaluated against a consumer's declared support. A matching identifier and a producer version contained by the consumer range are compatible.
