using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Qualithm.Platform.Api;
using Qualithm.Platform.Model;

namespace Qualithm.Platform.Tests;

public class PlatformClientTests
{
    private const string _teamId = "tm_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _deviceId = "dev_01JAYQ4T7Z9K3M5N8P2R6S0V1W";

    private static Func<string, string?> Env(params (string Name, string Value)[] values)
    {
        var map = values.ToDictionary(v => v.Name, v => v.Value);
        return name => map.GetValueOrDefault(name);
    }

    [Fact]
    public async Task SendsTheTokenToTheProductionApiByDefault()
    {
        var stub = new StubHandler(body: """{"data":{"current":1,"items":[],"last":1,"nextCursor":null}}""");
        using var platform = new PlatformClient(token: "qm_tok_test", environment: Env(), handler: stub);

        var page = await platform.Api<DevicesApi>().ListDevicesAsync(_teamId, limit: 10, cursor: "c1", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(page.Data.Items);
        var request = Assert.Single(stub.Requests);
        Assert.Equal($"https://api.qualithm.com/v1/teams/{_teamId}/devices?limit=10&cursor=c1", request.RequestUri?.ToString());
        Assert.Equal("Bearer qm_tok_test", request.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task ReadsTheTokenAndBaseUrlFromTheEnvironment()
    {
        var stub = new StubHandler(body: """{"status":"ok"}""");
        using var platform = new PlatformClient(
            environment: Env(("QUALITHM_API_TOKEN", "qm_tok_env"), ("QUALITHM_API_URL", "https://api.dev.qualithm.com/")),
            handler: stub);

        await platform.Api<HealthApi>().GetHealthzAsync(TestContext.Current.CancellationToken);

        var request = Assert.Single(stub.Requests);
        Assert.Equal("https://api.dev.qualithm.com/healthz", request.RequestUri?.ToString());
        Assert.Equal("Bearer qm_tok_env", request.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task PrefersArgumentsOverTheEnvironment()
    {
        var stub = new StubHandler(body: """{"status":"ok"}""");
        using var platform = new PlatformClient(
            token: "qm_tok_arg",
            baseUrl: "http://localhost:3000",
            environment: Env(("QUALITHM_API_TOKEN", "qm_tok_env"), ("QUALITHM_API_URL", "https://example.com")),
            handler: stub);

        await platform.Api<HealthApi>().GetHealthzAsync(TestContext.Current.CancellationToken);

        var request = Assert.Single(stub.Requests);
        Assert.Equal("http://localhost:3000/healthz", request.RequestUri?.ToString());
        Assert.Equal("Bearer qm_tok_arg", request.Headers.Authorization?.ToString());
    }

    [Fact]
    public void CreatesEachApiClassOnce()
    {
        using var platform = new PlatformClient(token: "qm_tok_test", environment: Env());

        Assert.Same(platform.Api<DevicesApi>(), platform.Api<DevicesApi>());
        Assert.Equal("https://api.qualithm.com", platform.Api<DevicesApi>().Configuration.BasePath);
    }

    [Fact]
    public void RejectsATypeThatIsNotAGeneratedApiClass()
    {
        using var platform = new PlatformClient(token: "qm_tok_test", environment: Env(), handler: new StubHandler());

        Assert.Throws<ArgumentException>(platform.Api<NotAnApi>);
    }

    [Fact]
    public void RefusesToStartWithoutAToken()
    {
        var error = Assert.Throws<PlatformException>(
            () => new PlatformClient(environment: Env(("QUALITHM_API_TOKEN", ""))));

        Assert.Equal(PlatformErrorCode.Unauthorized, error.Code);
        Assert.Equal(0, error.Status);
        Assert.Equal("api token missing: pass token or set QUALITHM_API_TOKEN", error.Message);
    }

    private static async Task<PlatformException> FailureAsync(StubHandler stub)
    {
        using var platform = new PlatformClient(token: "qm_tok_test", environment: Env(), handler: stub);
        return await Assert.ThrowsAsync<PlatformException>(
            () => platform.Api<DevicesApi>().GetDeviceAsync(_teamId, _deviceId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CarriesTheEnvelopesCodeMessageAndStatus()
    {
        var error = await FailureAsync(
            new StubHandler(HttpStatusCode.NotFound, """{"message":"device not found","code":"not_found"}"""));

        Assert.Equal(PlatformErrorCode.NotFound, error.Code);
        Assert.Equal(404, error.Status);
        Assert.Equal("device not found", error.Message);
    }

    [Fact]
    public async Task DecodesAnUnknownCodeToTheFallback()
    {
        var error = await FailureAsync(
            new StubHandler(
                HttpStatusCode.UnprocessableEntity,
                """{"message":"device limit reached","code":"device_limit_reached"}"""));

        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(422, error.Status);
        Assert.Equal("device limit reached", error.Message);
    }

    [Fact]
    public async Task DecodesACodeAddedAfterTheFirstRelease()
    {
        var error = await FailureAsync(
            new StubHandler(HttpStatusCode.Conflict, """{"message":"name taken","code":"name_taken"}"""));

        Assert.Equal(PlatformErrorCode.NameTaken, error.Code);
        Assert.Equal(409, error.Status);
    }

    public static TheoryData<PlatformErrorCode> KnownCodes() =>
        new(Enum.GetValues<PlatformErrorCode>().Where(code => code != PlatformErrorCode.Unknown));

    [Theory]
    [MemberData(nameof(KnownCodes))]
    public async Task DecodesEveryKnownCode(PlatformErrorCode code)
    {
        var wire = Regex.Replace(code.ToString(), "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
        var error = await FailureAsync(
            new StubHandler(HttpStatusCode.BadRequest, $$"""{"message":"failed","code":"{{wire}}"}"""));

        Assert.Equal(code, error.Code);
    }

    [Fact]
    public void KnowsEveryCodeInTheSyncedSpec()
    {
        using var spec = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "openapi.json")));
        var codes = spec.RootElement
            .GetProperty("components").GetProperty("schemas").GetProperty("ApiErrorCode")
            .GetProperty("x-extensible-enum").EnumerateArray().Select(code => code.GetString()).ToList();

        Assert.NotEmpty(codes);
        Assert.DoesNotContain(codes, code => PlatformErrorCodes.Parse(code) == PlatformErrorCode.Unknown);
    }

    [Fact]
    public void UnknownIsTheDefaultCode() => Assert.Equal(PlatformErrorCode.Unknown, default);

    [Theory]
    [InlineData("<html>bad gateway</html>")]
    [InlineData("""["not","an","envelope"]""")]
    [InlineData("""{"message":"","code":42}""")]
    public async Task NamesTheStatusWhenTheBodyIsNotAnEnvelope(string body)
    {
        var error = await FailureAsync(new StubHandler(HttpStatusCode.BadGateway, body));

        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(502, error.Status);
        Assert.Equal("request failed with status 502", error.Message);
    }

    [Fact]
    public async Task WrapsARequestThatNeverGotAResponse()
    {
        var cause = new HttpRequestException("Connection Refused");
        var error = await FailureAsync(new StubHandler(error: cause));

        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(0, error.Status);
        Assert.Equal("request failed: connection refused", error.Message);
        Assert.Same(cause, error.InnerException);
    }
}
