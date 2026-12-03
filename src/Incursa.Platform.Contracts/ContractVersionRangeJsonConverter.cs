// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

namespace Incursa.Platform.Contracts;

internal sealed class ContractVersionRangeJsonConverter : JsonConverter<ContractVersionRange>
{
    public override ContractVersionRange Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return ContractVersionRange.TryParse(value, out var range)
            ? range
            : throw new JsonException("The contract version range is invalid.");
    }

    public override void Write(Utf8JsonWriter writer, ContractVersionRange value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}
