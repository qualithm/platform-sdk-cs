using Qualithm.Platform.Api;
using Qualithm.Platform.Client;
using Qualithm.Platform.Model;

namespace Qualithm.Platform.Tests;

public class UnknownEnumConverterTests
{
    private const string _teamId = "tm_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _deviceId = "dev_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _memberId = "mbr_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _scopeId = "scp_de-fra-a_01JAYQ4T7Z9K3M5N8P2R6S0V1W";

    [Theory]
    [InlineData("\"member\"", Device.ParkedReasonEnum.Member)]
    [InlineData("\"idle\"", Device.ParkedReasonEnum.Idle)]
    [InlineData("\"quarantined\"", Device.ParkedReasonEnum.UnknownDefaultOpenApi)]
    [InlineData("null", null)]
    public async Task AnInnerEnumReadsAnUnknownValueAsUnknownDefault(string parkedReason, Device.ParkedReasonEnum? expected)
    {
        var stub = new StubHandler(body: $$$"""
            {"data":{"id":"{{{_deviceId}}}","scopeId":"{{{_scopeId}}}","scopeName":"Lab","teamId":"{{{_teamId}}}","name":"bench",
            "createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","parkedReason":{{{parkedReason}}}}}
            """);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: stub);

        var device = await platform.Api<DevicesApi>().GetDeviceAsync(_teamId, _deviceId, TestContext.Current.CancellationToken);

        Assert.Equal(expected, device.Data.ParkedReason);
    }

    [Theory]
    [InlineData("manager", MemberRole.Manager)]
    [InlineData("auditor", MemberRole.UnknownDefaultOpenApi)]
    [InlineData("7", MemberRole.UnknownDefaultOpenApi)]
    public async Task ATopLevelEnumReadsAnUnknownValueAsUnknownDefault(string role, MemberRole expected)
    {
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: new StubHandler(body: Member($"\"{role}\"")));

        var member = await platform.Api<MembersApi>().GetTeamMemberAsync(_teamId, _memberId, TestContext.Current.CancellationToken);

        Assert.Equal(expected, member.Data.Role);
    }

    [Fact]
    public async Task ANullRequiredEnumStillFails()
    {
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: new StubHandler(body: Member("null")));

        var error = await Assert.ThrowsAsync<ApiException>(() =>
            platform.Api<MembersApi>().GetTeamMemberAsync(_teamId, _memberId, TestContext.Current.CancellationToken));

        Assert.Contains("Cannot convert null value to Qualithm.Platform.Model.MemberRole", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEnumInAnArrayReadsAnUnknownValueAsUnknownDefault()
    {
        var stub = new StubHandler(body: $$$"""
            {"data":{"items":[{"id":"tok_01JAYQ4T7Z9K3M5N8P2R6S0V1W","accountId":"acc_01JAYQ4T7Z9K3M5N8P2R6S0V1W","teamId":"{{{_teamId}}}",
            "name":"ci","status":"active","role":"viewer","permissions":["device.read","future.perm"],"expiresAt":null,"lastUsedAt":null,
            "createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z"}],"nextCursor":null}}
            """);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: stub);

        var tokens = await platform.Api<ApiTokensApi>().ListApiTokensAsync(_teamId, cancellationToken: TestContext.Current.CancellationToken);

        var token = Assert.Single(tokens.Data.Items);
        Assert.Equal([ApiToken.PermissionsEnum.DeviceRead, ApiToken.PermissionsEnum.UnknownDefaultOpenApi], token.Permissions);
    }

    [Fact]
    public async Task AKnownValueIsWrittenAsItsWireName()
    {
        var stub = new StubHandler();
        using var platform = new PlatformClient(token: "qm_tok_test", environment: _ => null, handler: stub);

        await platform.Api<MembersApi>().UpdateTeamMemberAsync(
            _teamId, _memberId, new UpdateTeamMemberRequest(role: MemberRole.Viewer), TestContext.Current.CancellationToken);

        var request = Assert.Single(stub.Requests);
        Assert.NotNull(request.Content);
        var sent = await request.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal("""{"role":"viewer"}""", sent.Replace(" ", "").Replace("\n", "").Replace("\r", ""));
    }

    private static string Member(string role) => $$$"""
        {"data":{"id":"{{{_memberId}}}","accountId":"acc_01JAYQ4T7Z9K3M5N8P2R6S0V1W","teamId":"{{{_teamId}}}","role":{{{role}}},
        "accountEmail":"ada@example.com","accountName":"Ada","teamName":"Lab",
        "createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z"}}
        """;
}
