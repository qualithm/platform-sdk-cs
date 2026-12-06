using Newtonsoft.Json;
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
    /// with. An enum value this version doesn't know reads as <c>UnknownDefaultOpenApi</c>, through
    /// the converter the generated enums carry.
    /// </summary>
    private static readonly JsonSerializerSettings _settings = new()
    {
        ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
        ContractResolver = new DefaultContractResolver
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

