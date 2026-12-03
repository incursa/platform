// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

internal sealed class ContractVersionJsonConverter : JsonConverter<ContractVersion>
{
    public override ContractVersion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return ContractVersion.TryParse(value, out var version)
            ? version
            : throw new JsonException("The contract version is invalid.");
    }

    public override void Write(Utf8JsonWriter writer, ContractVersion value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}
