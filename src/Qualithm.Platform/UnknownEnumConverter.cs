using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Qualithm.Platform;

/// <summary>
/// Reads a string the enum doesn't define as its <c>UnknownDefaultOpenApi</c> member, so a value the
/// platform adds after this SDK was generated doesn't fail the call. Every generated string enum
/// takes this converter through <c>templates/modelEnum.mustache</c> and
/// <c>templates/modelInnerEnum.mustache</c>. Known values, <c>null</c> and writing behave exactly as
/// <see cref="StringEnumConverter"/>, except that integer values are refused; an enum without that
/// member still throws.
/// </summary>
internal sealed class UnknownEnumConverter : StringEnumConverter
{
    private const string _unknownMember = "UnknownDefaultOpenApi";

    /// <summary>
    /// Refuses integer values, so a numeric string reads as <c>UnknownDefaultOpenApi</c> rather than
    /// as a number the enum doesn't define.
    /// </summary>
    public UnknownEnumConverter() => AllowIntegerValues = false;

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType != JsonToken.String)
        {
            return base.ReadJson(reader, objectType, existingValue, serializer);
        }

        try
        {
            return base.ReadJson(reader, objectType, existingValue, serializer);
        }
        catch (JsonSerializationException) when (UnknownMember(objectType) is { } unknown)
        {
            return unknown;
        }
    }

    private static object? UnknownMember(Type objectType)
    {
        var enumType = Nullable.GetUnderlyingType(objectType) ?? objectType;
        return enumType.IsEnum && Enum.IsDefined(enumType, _unknownMember)
            ? Enum.Parse(enumType, _unknownMember)
            : null;
    }
}
