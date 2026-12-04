using Newtonsoft.Json;
using Qualithm.Platform.Api;
using Qualithm.Platform.Model;

namespace Qualithm.Platform.Tests;

public class OptionalValueTypeTests
{
    private const string _teamId = "tm_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _deviceId = "dev_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _scopeId = "scp_de-fra-a_01JAYQ4T7Z9K3M5N8P2R6S0V1W";

    [Fact]
    public void AnAbsentOptionalDateTimeIsNull()
    {
        var request = JsonConvert.DeserializeObject<RotateDeviceCredentialRequest>("{}");

        Assert.NotNull(request);
        Assert.Null(request.ExpiresAt);
    }

    [Fact]
    public void APresentOptionalDateTimeKeepsItsValue()
    {
        var request = JsonConvert.DeserializeObject<CreateDeviceCredentialRequest>(
            """{"label":"bench","expiresAt":"2027-01-02T03:04:05Z"}""");

        Assert.NotNull(request);
        Assert.Equal(new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc), request.ExpiresAt?.ToUniversalTime());
    }

    [Theory]
    [InlineData("{}", null)]
    [InlineData("""{"parked":false}""", false)]
    [InlineData("""{"parked":true}""", true)]
    public void AnOptionalBoolIsNullOnlyWhenAbsent(string json, bool? parked)
    {
        var request = JsonConvert.DeserializeObject<UpdateDeviceRequest>(json);

        Assert.NotNull(request);
        Assert.Equal(parked, request.Parked);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData(""","expiresInMinutes":30""", 30)]
    public void AnOptionalIntIsNullOnlyWhenAbsent(string expiresIn, int? expiresInMinutes)
    {
        var request = JsonConvert.DeserializeObject<CreateEnrollmentRequest>(
            $$$"""{"scopeId":"{{{_scopeId}}}"{{{expiresIn}}}}""");

        Assert.NotNull(request);
        Assert.Equal(expiresInMinutes, request.ExpiresInMinutes);
    }

    [Theory]
    [InlineData(null, """{"name":"bench"}""")]
    [InlineData(false, """{"name":"bench","parked":false}""")]
    public async Task AnUnsetOptionalValueIsLeftOutOfTheRequestBody(bool? parked, string body)
    {
        var stub = new StubHandler();
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: stub);

        await platform.Api<DevicesApi>().UpdateDeviceAsync(
            _teamId, _deviceId, new UpdateDeviceRequest(name: "bench", parked: parked), cancellationToken: TestContext.Current.CancellationToken);

        var request = Assert.Single(stub.Requests);
        Assert.NotNull(request.Content);
        var sent = await request.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal(body, sent.Replace(" ", "").Replace("\n", "").Replace("\r", ""));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData(""","deviceTotal":7""", 7L)]
    public async Task AResponseOptionalLongIsNullOnlyWhenAbsent(string deviceTotal, long? expected)
    {
        var stub = new StubHandler(body: $$$"""
            {"data":{"id":"{{{_scopeId}}}","teamId":"{{{_teamId}}}","parentId":"{{{_scopeId}}}","name":"Lab","zone":"de-fra-a",
            "createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z"{{{deviceTotal}}}}}
            """);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: stub);

        var scope = await platform.Api<ScopesApi>().GetScopeAsync(_teamId, _scopeId, TestContext.Current.CancellationToken);

        Assert.Equal(expected, scope.Data.DeviceTotal);
    }
}
