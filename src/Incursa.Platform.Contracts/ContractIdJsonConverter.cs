// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

internal sealed class ContractIdJsonConverter : JsonConverter<ContractId>
{
    public override ContractId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return ContractId.TryParse(value, out var id)
            ? id
            : throw new JsonException("The contract identifier is invalid.");
    }

    public override void Write(Utf8JsonWriter writer, ContractId value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}
