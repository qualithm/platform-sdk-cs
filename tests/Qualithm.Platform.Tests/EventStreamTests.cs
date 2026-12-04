using System.Net;
using System.Net.Sockets;
using System.Text;
using Qualithm.Platform.Model;

namespace Qualithm.Platform.Tests;

public class EventStreamTests
{
    private const string _teamId = "tm_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _deviceId = "dvc_defraa_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _scopeId = "scp_defraa_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _automationId = "aut_defraa_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _runId = "run_defraa_01JAYQ4T7Z9K3M5N8P2R6S0V1W";
    private const string _sentAt = "2026-10-26T09:30:00.000Z";
    private const string _openFrame = $$"""event: sse:open{{"\n"}}data: {"ok":true,"sentAt":"{{_sentAt}}"}{{"\n\n"}}""";
    private const string _closeFrame = $$"""event: sse:close{{"\n"}}data: {"sentAt":"{{_sentAt}}"}{{"\n\n"}}""";

    private static readonly DateTime _sentAtUtc = new(2026, 10, 26, 9, 30, 0, DateTimeKind.Utc);

    private static Func<string, string?> NoEnv() => _ => null;

    private static StubHandler Sse(params string[] frames) =>
        new(body: string.Concat(frames), contentType: "text/event-stream");

    private static string Frame(string name, string data, string? id = null) =>
        (id is null ? "" : $"id: {id}\n") + $"event: {name}\ndata: {data}\n\n";

    private static string[] CommonFrames() =>
    [
        ": connected\n",
        "retry: 1000\n",
        Frame("sse:open", $$"""{"ok":true,"sentAt":"{{_sentAt}}"}""", "1"),
        Frame("sse:gap", $$"""{"sentAt":"{{_sentAt}}"}""", "2"),
        Frame("sse:heartbeat", $$"""{"sentAt":"{{_sentAt}}"}""", "3"),
        Frame("sse:keepalive", $$"""{"sentAt":"{{_sentAt}}"}""", "4"),
        Frame("sse:rotate", $$"""{"sentAt":"{{_sentAt}}","closeInMs":30000}""", "5"),
        Frame(
            "device.state",
            $$"""{"deviceId":"{{_deviceId}}","online":true,"scopeId":"{{_scopeId}}","lastSeenAt":"{{_sentAt}}","metrics":{"temp":21.5} }""",
            "6"),
        Frame("device.state", $$"""{"deviceId":"{{_deviceId}}","online":false}""", "7"),
        Frame("sse:error", """{"status":401,"message":"token revoked","code":"unauthorized"}""", "9"),
        Frame("sse:frobnicate", """{"x":1}""", "10"),
        Frame("sse:close", $$"""{"sentAt":"{{_sentAt}}"}""", "11"),
        Frame("sse:open", $$"""{"ok":true,"sentAt":"{{_sentAt}}"}""", "12"),
    ];

    private static async Task<List<T>> ReadAllAsync<T>(IAsyncEnumerable<T> events)
    {
        var read = new List<T>();
        await foreach (var e in events)
        {
            read.Add(e);
        }

        return read;
    }

    [Fact]
    public async Task ReadsEveryTeamEventAndEndsAfterClose()
    {
        var frames = CommonFrames().ToList();
        frames.Insert(
            9,
            Frame(
                "automation.run",
                $$"""{"id":"{{_runId}}","automationId":"{{_automationId}}","triggerType":"manual","status":"succeeded","steps":[],"lastError":null,"triggeredAt":"{{_sentAt}}","executedAt":null}""",
                "8"));
        var stub = Sse([.. frames]);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var events = await ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken));

        Assert.Equal(11, events.Count);
        Assert.Equal("1,2,3,4,5,6,7,8,9,10,11", string.Join(',', events.Select(e => e.Id)));
        var open = Assert.IsType<TeamEvent.Open>(events[0]);
        Assert.True(open.Data.Ok);
        Assert.Equal(_sentAtUtc, open.Data.SentAt.ToUniversalTime());
        Assert.IsType<TeamEvent.Gap>(events[1]);
        Assert.IsType<TeamEvent.Heartbeat>(events[2]);
        Assert.IsType<TeamEvent.Keepalive>(events[3]);
        Assert.Equal(30000, Assert.IsType<TeamEvent.Rotate>(events[4]).Data.CloseInMs);

        var online = Assert.IsType<TeamEvent.DeviceState>(events[5]).Data;
        Assert.Equal(_deviceId, online.DeviceId);
        Assert.True(online.Online);
        Assert.Equal(_scopeId, online.ScopeId);
        Assert.Equal(_sentAtUtc, online.LastSeenAt?.ToUniversalTime());
        Assert.Equal(21.5m, online.Metrics["temp"]);

        var offline = Assert.IsType<TeamEvent.DeviceState>(events[6]).Data;
        Assert.Equal(_deviceId, offline.DeviceId);
        Assert.False(offline.Online);
        Assert.Null(offline.ScopeId);
        Assert.Null(offline.LastSeenAt);
        Assert.Null(offline.Metrics);

        var run = Assert.IsType<TeamEvent.AutomationRun>(events[7]).Data;
        Assert.Equal(_runId, run.Id);
        Assert.Equal(_automationId, run.AutomationId);
        Assert.Equal(AutomationRun.StatusEnum.Succeeded, run.Status);

        var error = Assert.IsType<TeamEvent.Error>(events[8]);
        Assert.Equal(PlatformErrorCode.Unauthorized, error.Code);
        Assert.Equal(401, error.Data.Status);
        Assert.Equal("token revoked", error.Data.Message);

        var unknown = Assert.IsType<TeamEvent.Unknown>(events[9]);
        Assert.Equal("sse:frobnicate", unknown.Name);
        Assert.Equal("""{"x":1}""", unknown.Data);
        Assert.Equal("10", unknown.Id);

        Assert.IsType<TeamEvent.Close>(events[10]);
    }

    [Fact]
    public async Task ReadsEverySharedDashboardEventAndEndsAfterClose()
    {
        var frames = CommonFrames().ToList();
        frames[7] = Frame(
            "device.state",
            $$"""{"deviceId":"{{_deviceId}}","online":true,"lastSeenAt":"{{_sentAt}}","metrics":{"temp":21.5} }""",
            "6");
        frames.Insert(
            9,
            Frame(
                "automation.run",
                $$"""{"automationId":"{{_automationId}}","status":"failed","triggeredAt":"{{_sentAt}}","executedAt":"{{_sentAt}}"}""",
                "8"));
        var stub = Sse([.. frames]);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var events = await ReadAllAsync(
            platform.StreamSharedDashboardEventsAsync("shr_tok", TestContext.Current.CancellationToken));

        Assert.Equal(11, events.Count);
        Assert.Equal("1,2,3,4,5,6,7,8,9,10,11", string.Join(',', events.Select(e => e.Id)));
        Assert.True(Assert.IsType<SharedDashboardEvent.Open>(events[0]).Data.Ok);
        Assert.IsType<SharedDashboardEvent.Gap>(events[1]);
        Assert.IsType<SharedDashboardEvent.Heartbeat>(events[2]);
        Assert.IsType<SharedDashboardEvent.Keepalive>(events[3]);

        // The shared stream has no sse:rotate, so it reads as unknown.
        var rotate = Assert.IsType<SharedDashboardEvent.Unknown>(events[4]);
        Assert.Equal("sse:rotate", rotate.Name);

        var online = Assert.IsType<SharedDashboardEvent.DeviceState>(events[5]).Data;
        Assert.True(online.Online);
        Assert.Equal(_sentAtUtc, online.LastSeenAt?.ToUniversalTime());
        Assert.Equal(21.5m, online.Metrics["temp"]);

        var offline = Assert.IsType<SharedDashboardEvent.DeviceState>(events[6]).Data;
        Assert.Equal(_deviceId, offline.DeviceId);
        Assert.False(offline.Online);
        Assert.Null(offline.LastSeenAt);
        Assert.Null(offline.Metrics);

        var run = Assert.IsType<SharedDashboardEvent.AutomationRun>(events[7]).Data;
        Assert.Equal(_automationId, run.AutomationId);
        Assert.Equal(SharedAutomationRunChange.StatusEnum.Failed, run.Status);
        Assert.Equal(_sentAtUtc, run.ExecutedAt?.ToUniversalTime());

        Assert.Equal(PlatformErrorCode.Unauthorized, Assert.IsType<SharedDashboardEvent.Error>(events[8]).Code);
        Assert.Equal("sse:frobnicate", Assert.IsType<SharedDashboardEvent.Unknown>(events[9]).Name);
        Assert.IsType<SharedDashboardEvent.Close>(events[10]);
    }

    [Fact]
    public async Task SendsTheApiTokenToTheTeamStream()
    {
        var stub = Sse(_openFrame, _closeFrame);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        await ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken));

        var request = Assert.Single(stub.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal($"https://api.qualithm.com/v1/teams/{_teamId}/events", request.RequestUri?.ToString());
        Assert.Equal("text/event-stream", Assert.Single(request.Headers.Accept).MediaType);
        Assert.True(request.Headers.CacheControl?.NoCache);
        Assert.Equal("Bearer qm_tok_test", request.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task SendsTheShareTokenAndNeverTheApiTokenToTheSharedStream()
    {
        var stub = Sse(_openFrame, _closeFrame);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        await ReadAllAsync(platform.StreamSharedDashboardEventsAsync("shr_tok", TestContext.Current.CancellationToken));

        var request = Assert.Single(stub.Requests);
        Assert.Equal("https://api.qualithm.com/v1/shared/dashboard/events", request.RequestUri?.ToString());
        Assert.Equal("text/event-stream", Assert.Single(request.Headers.Accept).MediaType);
        Assert.True(request.Headers.CacheControl?.NoCache);
        Assert.Equal("Share shr_tok", request.Headers.Authorization?.ToString());
        Assert.DoesNotContain("qm_tok_test", request.Headers.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public async Task ParsesEveryLineEnding(string ending)
    {
        var body = string.Join(
            ending,
            "\uFEFF: a comment",
            "id: 7",
            "event: notice",
            "data:first",
            "data:  second",
            "data",
            "",
            "id: 8",
            "event: sse:heartbeat",
            "",
            "id: 9\0",
            "data: no name",
            "",
            "event: sse:open",
            "data: never dispatched");
        var stub = new StubHandler(body: body, contentType: "text/event-stream");
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        // The body ends with no sse:close, which fails the stream so the caller reconnects.
        var events = new List<TeamEvent>();
        var error = await Assert.ThrowsAsync<PlatformException>(async () =>
        {
            await foreach (var e in platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken))
            {
                events.Add(e);
            }
        });

        Assert.Equal("event stream failed: ended before sse:close", error.Message);
        Assert.Equal(0, error.Status);
        Assert.Equal(2, events.Count);
        var notice = Assert.IsType<TeamEvent.Unknown>(events[0]);
        Assert.Equal("notice", notice.Name);
        Assert.Equal("first\n second\n", notice.Data);
        Assert.Equal("7", notice.Id);

        // A frame with no data is dropped, an id holding NUL is ignored, and no name reads as message.
        var message = Assert.IsType<TeamEvent.Unknown>(events[1]);
        Assert.Equal("message", message.Name);
        Assert.Equal("no name", message.Data);
        Assert.Null(message.Id);
    }

    [Fact]
    public async Task StripsExactlyOneLeadingBom()
    {
        var stub = Sse("\uFEFF\uFEFFevent: notice\ndata: x\n\n", _closeFrame);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var events = await ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken));

        // The second BOM stays on the field name, so the event line is an unknown field.
        Assert.Equal("message", Assert.IsType<TeamEvent.Unknown>(events[0]).Name);
        Assert.IsType<TeamEvent.Close>(events[1]);
    }

    [Fact]
    public async Task ReadsAnEnumValueThisVersionDoesNotKnowAsTheUnknownDefault()
    {
        var stub = Sse(
            Frame(
                "automation.run",
                $$"""{"id":"{{_runId}}","automationId":"{{_automationId}}","triggerType":"geofence","status":"paused","steps":[{"index":0,"kind":"loop","outcome":"passed"}],"lastError":null,"triggeredAt":"{{_sentAt}}","executedAt":null}"""),
            _closeFrame);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var events = await ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken));

        var run = Assert.IsType<TeamEvent.AutomationRun>(events[0]).Data;
        Assert.Equal(AutomationRun.StatusEnum.UnknownDefaultOpenApi, run.Status);
        Assert.Equal(AutomationRun.TriggerTypeEnum.UnknownDefaultOpenApi, run.TriggerType);
        Assert.Equal(AutomationRunStep.KindEnum.UnknownDefaultOpenApi, Assert.Single(run.Steps).Kind);
        Assert.Equal(AutomationRunStep.OutcomeEnum.Passed, run.Steps[0].Outcome);
    }

    [Fact]
    public async Task ReadsASharedEnumValueThisVersionDoesNotKnowAsTheUnknownDefault()
    {
        var stub = Sse(
            Frame(
                "automation.run",
                $$"""{"automationId":"{{_automationId}}","status":"paused","triggeredAt":"{{_sentAt}}","executedAt":null}"""),
            _closeFrame);
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var events = await ReadAllAsync(
            platform.StreamSharedDashboardEventsAsync("shr_tok", TestContext.Current.CancellationToken));

        var run = Assert.IsType<SharedDashboardEvent.AutomationRun>(events[0]).Data;
        Assert.Equal(SharedAutomationRunChange.StatusEnum.UnknownDefaultOpenApi, run.Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized", PlatformErrorCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, "forbidden", PlatformErrorCode.Forbidden)]
    public async Task ThrowsTheErrorResponseWhenTheTeamStreamDoesNotOpen(
        HttpStatusCode status,
        string code,
        PlatformErrorCode expected)
    {
        var stub = new StubHandler(status, $$"""{"message":"no access","code":"{{code}}"}""");
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal(expected, error.Code);
        Assert.Equal((int)status, error.Status);
        Assert.Equal("no access", error.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized", PlatformErrorCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound, "not_found", PlatformErrorCode.NotFound)]
    public async Task ThrowsTheErrorResponseWhenTheSharedStreamDoesNotOpen(
        HttpStatusCode status,
        string code,
        PlatformErrorCode expected)
    {
        var stub = new StubHandler(status, $$"""{"message":"share link not found","code":"{{code}}"}""");
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(
                platform.StreamSharedDashboardEventsAsync("shr_tok", TestContext.Current.CancellationToken)));

        Assert.Equal(expected, error.Code);
        Assert.Equal((int)status, error.Status);
    }

    [Theory]
    [InlineData("sse:open", "not json")]
    [InlineData("device.state", "{}")]
    [InlineData("sse:open", "null")]
    public async Task ThrowsWhenDataDoesNotDecode(string name, string data)
    {
        var stub = Sse(Frame(name, data));
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(0, error.Status);
        Assert.Equal($"event stream failed: event {name} doesn't decode", error.Message);
        Assert.IsAssignableFrom<Newtonsoft.Json.JsonException>(error.InnerException);
    }

    [Fact]
    public async Task ThrowsWhenTheSharedStreamsDataDoesNotDecode()
    {
        var stub = Sse(Frame("device.state", "[]"));
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(
                platform.StreamSharedDashboardEventsAsync("shr_tok", TestContext.Current.CancellationToken)));

        Assert.Equal("event stream failed: event device.state doesn't decode", error.Message);
    }

    [Fact]
    public async Task ThrowsWhenTheResponseIsNotAnEventStream()
    {
        var stub = new StubHandler(body: """{"data":{}}""");
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal(0, error.Status);
        Assert.Equal("event stream failed: response isn't text/event-stream", error.Message);
    }

    [Fact]
    public async Task ThrowsOnALineLongerThanOneMebibyte()
    {
        var stub = Sse(Frame("sse:open", new string('x', (1024 * 1024) + 1)));
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: stub);

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal("event stream failed: line longer than 1 MiB", error.Message);
    }

    [Fact]
    public async Task WrapsARequestThatNeverGotAResponse()
    {
        var cause = new HttpRequestException("Connection Refused");
        using var platform = new PlatformClient(
            token: "qm_tok_test",
            environment: NoEnv(),
            handler: new StubHandler(error: cause));

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal(0, error.Status);
        Assert.Equal("request failed: connection refused", error.Message);
        Assert.Same(cause, error.InnerException);
    }

    [Fact]
    public async Task WrapsAMalformedBaseUrl()
    {
        using var platform = new PlatformClient(
            token: "qm_tok_test",
            baseUrl: "not a url",
            environment: NoEnv(),
            handler: new StubHandler());

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(0, error.Status);
        Assert.IsType<UriFormatException>(error.InnerException);
    }

    [Fact]
    public void RejectsAnEmptyTeamIdOrShareToken()
    {
        using var platform = new PlatformClient(token: "qm_tok_test", environment: NoEnv(), handler: new StubHandler());

        Assert.Throws<ArgumentException>(() => platform.StreamEventsAsync("", TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => platform.StreamSharedDashboardEventsAsync("", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeliversABareCrFrameBeforeTheNextOneArrives()
    {
        var next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var server = SseServer.Start(async (body, stop) =>
        {
            await body.WriteAsync(Encoding.UTF8.GetBytes($$"""event: sse:open{{"\r"}}data: {"ok":true,"sentAt":"{{_sentAt}}"}{{"\r\r"}}"""), stop);
            await body.FlushAsync(stop);
            await next.Task.WaitAsync(stop);
            await body.WriteAsync(Encoding.UTF8.GetBytes($$"""{{"\n"}}event: sse:close{{"\r"}}data: {"sentAt":"{{_sentAt}}"}{{"\r\r"}}"""), stop);
        });
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv());

        await using var events = platform
            .StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

        Assert.True(await events.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.IsType<TeamEvent.Open>(events.Current);
        next.SetResult();
        Assert.True(await events.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.IsType<TeamEvent.Close>(events.Current);
        Assert.False(await events.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal("Bearer qm_tok_test", server.Request?.Authorization);
    }

    [Fact]
    public async Task ThrowsWhenTheBodyEndsBeforeClose()
    {
        await using var server = SseServer.Start(async (body, stop) =>
        {
            await body.WriteAsync(Encoding.UTF8.GetBytes(_openFrame), stop);
            await body.FlushAsync(stop);
        });
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv());

        var events = new List<TeamEvent>();
        var error = await Assert.ThrowsAsync<PlatformException>(async () =>
        {
            await foreach (var e in platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken))
            {
                events.Add(e);
            }
        });

        Assert.IsType<TeamEvent.Open>(Assert.Single(events));
        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(0, error.Status);
        Assert.Equal("event stream failed: ended before sse:close", error.Message);
    }

    [Fact]
    public async Task ThrowsWhenNoDataArrivesWithinTheIdleTimeout()
    {
        await using var server = SseServer.Start(async (body, stop) =>
        {
            await body.WriteAsync(Encoding.UTF8.GetBytes(_openFrame), stop);
            await body.FlushAsync(stop);
            await Task.Delay(Timeout.Infinite, stop);
        });
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv())
        {
            StreamIdleTimeout = TimeSpan.FromMilliseconds(200),
        };

        var events = new List<TeamEvent>();
        var error = await Assert.ThrowsAsync<PlatformException>(async () =>
        {
            await foreach (var e in platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken))
            {
                events.Add(e);
            }
        });

        // The idle timer cancels the socket read; that must read as idle, not as a dropped connection.
        Assert.IsType<TeamEvent.Open>(Assert.Single(events));
        Assert.Equal(0, error.Status);
        Assert.Equal("event stream failed: no data for 0.2 seconds", error.Message);
        Assert.IsType<TimeoutException>(error.InnerException);
    }

    [Fact]
    public async Task ThrowsWhenTheHeadersDoNotArriveWithinTheIdleTimeout()
    {
        await using var server = SseServer.Start(write: null);
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv())
        {
            StreamIdleTimeout = TimeSpan.FromMilliseconds(200),
        };

        var error = await Assert.ThrowsAsync<PlatformException>(
            () => ReadAllAsync(platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken)));

        Assert.Equal(0, error.Status);
        Assert.Equal("event stream failed: no data for 0.2 seconds", error.Message);
        Assert.IsType<TimeoutException>(error.InnerException);
    }

    [Fact]
    public async Task CancellingEndsAReadOnAnOpenConnection()
    {
        await using var server = SseServer.Start(async (body, stop) =>
        {
            await body.WriteAsync(Encoding.UTF8.GetBytes(_openFrame), stop);
            await body.FlushAsync(stop);
            await Task.Delay(Timeout.Infinite, stop);
        });
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv());
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await using var events = platform.StreamEventsAsync(_teamId, cancel.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.True(await events.MoveNextAsync());
        var read = events.MoveNextAsync().AsTask();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(read.IsCompleted);
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LeavingTheLoopClosesTheStreamQuietly()
    {
        await using var server = SseServer.Start(async (body, stop) =>
        {
            await body.WriteAsync(Encoding.UTF8.GetBytes(_openFrame), stop);
            await body.FlushAsync(stop);
            await Task.Delay(Timeout.Infinite, stop);
        });
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv());

        await foreach (var e in platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken))
        {
            Assert.IsType<TeamEvent.Open>(e);
            break;
        }
    }

    [Fact]
    public async Task ThrowsWhenTheConnectionDropsMidStream()
    {
        await using var server = SseServer.Start(
            async (body, stop) =>
            {
                await body.WriteAsync(Encoding.UTF8.GetBytes(_openFrame + "event: sse:heart"), stop);
                await body.FlushAsync(stop);
            },
            contentLength: 4096);
        using var platform = new PlatformClient(token: "qm_tok_test", baseUrl: server.BaseUrl, environment: NoEnv());

        var events = new List<TeamEvent>();
        var error = await Assert.ThrowsAsync<PlatformException>(async () =>
        {
            await foreach (var e in platform.StreamEventsAsync(_teamId, TestContext.Current.CancellationToken))
            {
                events.Add(e);
            }
        });

        Assert.IsType<TeamEvent.Open>(Assert.Single(events));
        Assert.Equal(PlatformErrorCode.Unknown, error.Code);
        Assert.Equal(0, error.Status);
        Assert.StartsWith("request failed: ", error.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<IOException>(error.InnerException);
    }

    /// <summary>The request line and headers one connection sent.</summary>
    private sealed record ReceivedRequest(string Head)
    {
        public string? Authorization => Head
            .Split("\r\n")
            .FirstOrDefault(line => line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase))?["Authorization:".Length..]
            .Trim();
    }

    /// <summary>A one-connection HTTP/1.1 server on loopback that answers with an event stream written by the test.</summary>
    private sealed class SseServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _serving;

        private SseServer(Func<Stream, CancellationToken, Task>? write, int? contentLength)
        {
            _listener.Start();
            _serving = ServeAsync(write, contentLength);
        }

        public string BaseUrl => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";

        public ReceivedRequest? Request { get; private set; }

        public static SseServer Start(Func<Stream, CancellationToken, Task>? write, int? contentLength = null) => new(write, contentLength);

        private async Task ServeAsync(Func<Stream, CancellationToken, Task>? write, int? contentLength)
        {
            using var client = await _listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            var head = new StringBuilder();
            var buffer = new byte[1];
            while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)
                && await stream.ReadAsync(buffer) > 0)
            {
                head.Append((char)buffer[0]);
            }

            Request = new ReceivedRequest(head.ToString());
            if (write is null)
            {
                // Accept the request and never answer it.
                await Task.Delay(Timeout.Infinite, _stop.Token);
                return;
            }

            var length = contentLength is { } n ? $"Content-Length: {n}\r\n" : "Connection: close\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\n{length}\r\n"));
            await write(stream, _stop.Token);
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            _listener.Stop();
            try
            {
                await _serving;
            }
            catch (Exception e) when (e is OperationCanceledException or IOException or SocketException or ObjectDisposedException)
            {
                // The test ended the connection or the run.
            }

            _stop.Dispose();
        }
    }
}
