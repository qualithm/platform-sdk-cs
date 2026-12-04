using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Qualithm.Platform;

/// <summary>One Server-Sent Events frame, as sent.</summary>
/// <param name="Name">The <c>event:</c> field, or <c>message</c> when the frame has none.</param>
/// <param name="Data">The <c>data:</c> lines, joined with <c>\n</c>.</param>
/// <param name="Id">The frame's own <c>id:</c> field, if it has one.</param>
internal sealed record ServerSentEvent(string Name, string Data, string? Id)
{
    /// <summary>
    /// The generated <c>ApiClient</c>'s <c>SerializerSettings</c>, which every generated model reads
    /// with, except that an enum value this version doesn't know reads as the enum's
    /// <c>UnknownDefaultOpenApi</c> member instead of failing the stream.
    /// </summary>
    private static readonly JsonSerializerSettings _settings = new()
    {
        ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
        ContractResolver = new LenientEnumContractResolver
        {
            NamingStrategy = new CamelCaseNamingStrategy { OverrideSpecifiedNames = false },
        },
    };

    /// <summary>Decodes <see cref="Data"/> as a generated model.</summary>
    /// <typeparam name="T">The generated model.</typeparam>
    /// <returns>The decoded payload.</returns>
    /// <exception cref="JsonException">When the data isn't the model's JSON.</exception>
    internal T Payload<T>() =>
        JsonConvert.DeserializeObject<T>(Data, _settings) ?? throw new JsonSerializationException("null data");
}


/// <summary>Swaps each generated <see cref="StringEnumConverter"/> for a <see cref="LenientEnumConverter"/>.</summary>
internal sealed class LenientEnumContractResolver : DefaultContractResolver
{
    private static readonly LenientEnumConverter _converter = new();

    /// <inheritdoc/>
    protected override JsonContract CreateContract(Type objectType)
    {
        var contract = base.CreateContract(objectType);
        if (contract.Converter is StringEnumConverter)
        {
            contract.Converter = _converter;
        }

        return contract;
    }

    /// <inheritdoc/>
    protected override JsonProperty CreateProperty(System.Reflection.MemberInfo member, MemberSerialization memberSerialization)
    {
        var property = base.CreateProperty(member, memberSerialization);
        if (property.Converter is StringEnumConverter)
        {
            property.Converter = _converter;
        }

        return property;
    }
}

/// <summary>
/// Reads an enum string as <see cref="StringEnumConverter"/> does, but reads a value the enum
/// doesn't have as its <c>UnknownDefaultOpenApi</c> member, which the generator adds to every enum.
/// </summary>
internal sealed class LenientEnumConverter : StringEnumConverter
{
    /// <inheritdoc/>
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        try
        {
            return base.ReadJson(reader, objectType, existingValue, serializer);
        }
        catch (JsonSerializationException) when (
            reader.TokenType == JsonToken.String
            && Enum.TryParse(Nullable.GetUnderlyingType(objectType) ?? objectType, "UnknownDefaultOpenApi", out var unknown))
        {
            return unknown;
        }
    }
}
