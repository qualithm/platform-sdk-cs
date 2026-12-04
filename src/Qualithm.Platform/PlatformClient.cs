using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Qualithm.Platform.Client;

namespace Qualithm.Platform;

/// <summary>
/// The Qualithm Platform API, authenticated with one API token. Each generated <c>…Api</c> class
/// is one resource group from the spec:
/// <code>
/// using var platform = new PlatformClient();
/// var page = await platform.Api&lt;DevicesApi&gt;().ListDevicesAsync();
/// </code>
/// Every error response and failed request throws a <see cref="PlatformException"/>.
/// <para>
/// The event streams answer only Server-Sent Events, so read them with
/// <see cref="StreamEventsAsync"/> and <see cref="StreamSharedDashboardEventsAsync"/>, not the
/// generated <c>EventsApi.StreamEventsAsync</c> and <c>DashboardsApi.StreamSharedDashboardEventsAsync</c>.
/// </para>
/// </summary>
public sealed class PlatformClient : IDisposable
{
    /// <summary>The production API; <c>QUALITHM_API_URL</c> or <c>baseUrl</c> points the client elsewhere.</summary>
    public const string DefaultBaseUrl = "https://api.qualithm.com";

    /// <summary>An <c>Authorization</c> header that replaces the API token on one request.</summary>
    private static readonly HttpRequestOptionsKey<AuthenticationHeaderValue> _authorizationOverride =
        new("Qualithm.Platform.Authorization");

    private readonly HttpClient _http;
    private readonly HttpClient _streamHttp;
    private readonly ConcurrentDictionary<Type, IApiAccessor> _apis = new();

    /// <summary>Creates a client.</summary>
    /// <param name="token">An API token (<c>qm_tok_…</c>). Defaults to <c>QUALITHM_API_TOKEN</c>.</param>
    /// <param name="baseUrl">The API's base URL. Defaults to <c>QUALITHM_API_URL</c>, else the production API.</param>
    /// <param name="environment">
    /// Where the defaults are read from. Defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>.
    /// </param>
    /// <param name="handler">
    /// The transport. Defaults to <see cref="SocketsHttpHandler"/>. The client disposes it.
    /// </param>
    /// <exception cref="PlatformException">
    /// With code <see cref="PlatformErrorCode.Unauthorized"/> when no token is given or set in
    /// <c>QUALITHM_API_TOKEN</c>.
    /// </exception>
    public PlatformClient(
        string? token = null,
        string? baseUrl = null,
        Func<string, string?>? environment = null,
        HttpMessageHandler? handler = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        string? Set(string name) => environment(name) is { Length: > 0 } value ? value : null;

        token ??= Set("QUALITHM_API_TOKEN");
        if (string.IsNullOrEmpty(token))
        {
            throw new PlatformException(
                "api token missing: pass token or set QUALITHM_API_TOKEN",
                PlatformErrorCode.Unauthorized,
                0);
        }

        var url = (baseUrl ?? Set("QUALITHM_API_URL") ?? DefaultBaseUrl).TrimEnd('/');
        Configuration = new Configuration { BasePath = url };
        var platformHandler = new PlatformHandler(token, handler ?? new SocketsHttpHandler());
        _http = new HttpClient(platformHandler);
        // The streams share the transport, without the overall timeout: a stream stays open.
        _streamHttp = new HttpClient(platformHandler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>The generated client configuration every API class shares.</summary>
    public Configuration Configuration { get; }

    /// <summary>
    /// How long an event stream waits for its headers, and then for each read, before it fails; the
    /// server sends a heartbeat or keepalive well within it. Settable for tests only.
    /// </summary>
    internal TimeSpan StreamIdleTimeout { get; set; } = TimeSpan.FromSeconds(45);

    /// <summary>One generated API class, bound to this client and created once.</summary>
    /// <typeparam name="T">A generated API class, such as <c>DevicesApi</c>.</typeparam>
    /// <returns>The instance for this client.</returns>
    public T Api<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>()
        where T : class, IApiAccessor =>
        (T)_apis.GetOrAdd(typeof(T), _ => Create<T>());

    /// <summary>
    /// Opens the team's live event stream: each <c>device.state</c> and <c>automation.run</c> as it
    /// happens, with the <c>sse:*</c> events that run the stream.
    /// </summary>
    /// <remarks>
    /// The request opens when enumeration starts, and leaving the loop or cancelling
    /// <paramref name="cancellationToken"/> closes it. The stream doesn't reconnect: it ends after
    /// <c>sse:close</c>, and you open a new one unless an <c>sse:error</c> came first. A body that
    /// ends before <c>sse:close</c> throws, so reconnect then too. It has no overall timeout, but
    /// fails when the headers or the next data take longer than 45 seconds. Each stream is a new
    /// connection that never resumes, so <c>sse:gap</c> doesn't arrive on it.
    /// </remarks>
    /// <param name="teamId">The team the token belongs to.</param>
    /// <param name="cancellationToken">Closes the stream; iteration then throws <see cref="OperationCanceledException"/>.</param>
    /// <returns>The stream's events, in order.</returns>
    /// <exception cref="ArgumentException">When <paramref name="teamId"/> is empty.</exception>
    /// <exception cref="PlatformException">
    /// While iterating: when the stream doesn't open, the connection drops, idles or ends before
    /// <c>sse:close</c>, or an event's data doesn't decode.
    /// </exception>
    public IAsyncEnumerable<TeamEvent> StreamEventsAsync(string teamId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(teamId);
        return ReadStreamAsync(
            $"/v1/teams/{Uri.EscapeDataString(teamId)}/events",
            null,
            TeamEvent.From,
            e => e is TeamEvent.Close,
            cancellationToken);
    }

    /// <summary>
    /// Opens a shared dashboard's live event stream, authenticated with its share link's token
    /// instead of this client's API token.
    /// </summary>
    /// <remarks>
    /// It reads like <see cref="StreamEventsAsync"/>: it ends after <c>sse:close</c>, and you open a
    /// new one unless an <c>sse:error</c> came first.
    /// </remarks>
    /// <param name="shareToken">The share link's token, sent as <c>Authorization: Share &lt;token&gt;</c>.</param>
    /// <param name="cancellationToken">Closes the stream; iteration then throws <see cref="OperationCanceledException"/>.</param>
    /// <returns>The stream's events, in order.</returns>
    /// <exception cref="ArgumentException">When <paramref name="shareToken"/> is empty.</exception>
    /// <exception cref="PlatformException">
    /// While iterating: when the stream doesn't open, the connection drops, idles or ends before
    /// <c>sse:close</c>, or an event's data doesn't decode.
    /// </exception>
    public IAsyncEnumerable<SharedDashboardEvent> StreamSharedDashboardEventsAsync(
        string shareToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(shareToken);
        return ReadStreamAsync(
            "/v1/shared/dashboard/events",
            new AuthenticationHeaderValue("Share", shareToken),
            SharedDashboardEvent.From,
            e => e is SharedDashboardEvent.Close,
            cancellationToken);
    }

    /// <summary>Releases the HTTP clients and the transport.</summary>
    public void Dispose()
    {
        _streamHttp.Dispose();
        _http.Dispose();
    }

    /// <summary>Opens one stream and yields its typed events until it ends or <paramref name="ends"/> says so.</summary>
    private async IAsyncEnumerable<T> ReadStreamAsync<T>(
        string path,
        AuthenticationHeaderValue? authorization,
        Func<ServerSentEvent, T> decode,
        Func<T, bool> ends,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var response = await OpenStreamAsync(path, authorization, cancellationToken).ConfigureAwait(false);
        var reader = new ServerSentEventReader(
            await BodyAsync(response, cancellationToken).ConfigureAwait(false),
            StreamIdleTimeout);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false) is { } frame)
        {
            var e = Decode(frame, decode);
            yield return e;
            if (ends(e))
            {
                yield break;
            }
        }

        throw PlatformException.FromStream("ended before sse:close");
    }

    /// <summary>Sends the stream request and returns its response once the headers arrive, or throws its error.</summary>
    private async Task<HttpResponseMessage> OpenStreamAsync(
        string path,
        AuthenticationHeaderValue? authorization,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        using var headers = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        headers.CancelAfter(StreamIdleTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(Configuration.BasePath + path));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            if (authorization is not null)
            {
                request.Options.Set(_authorizationOverride, authorization);
            }

            response = await _streamHttp
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, headers.Token)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is UriFormatException or InvalidOperationException or NotSupportedException or ArgumentException)
        {
            // A malformed base URL, or a request the transport can't send.
            throw PlatformException.FromTransport(e);
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw ServerSentEventReader.Idle(StreamIdleTimeout, e);
        }

        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
        {
            response.Dispose();
            throw PlatformException.FromStream("response isn't text/event-stream");
        }

        return response;
    }

    /// <summary>The response's body, or the transport error that kept it.</summary>
    private static async Task<Stream> BodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or HttpRequestException)
        {
            throw PlatformException.FromTransport(e);
        }
    }

    /// <summary>Types one frame, or throws when its data isn't the event's model.</summary>
    private static T Decode<T>(ServerSentEvent frame, Func<ServerSentEvent, T> decode)
    {
        try
        {
            return decode(frame);
        }
        catch (JsonException e)
        {
            // The parser's message can quote the body, so it stays on the cause.
            throw PlatformException.FromStream($"event {frame.Name} doesn't decode", e);
        }
    }

    private T Create<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>()
        where T : class, IApiAccessor
    {
        var constructor = typeof(T).GetConstructor([typeof(HttpClient), typeof(Configuration), typeof(HttpClientHandler)])
            ?? throw new ArgumentException($"{typeof(T).Name} is not a generated API class", nameof(T));
        return (T)constructor.Invoke([_http, Configuration, null]);
    }

    /// <summary>Signs every request and turns every failure into a <see cref="PlatformException"/>.</summary>
    private sealed class PlatformHandler(string token, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private readonly AuthenticationHeaderValue _authorization = new("Bearer", token);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            request.Headers.Authorization = request.Options.TryGetValue(_authorizationOverride, out var authorization)
                ? authorization
                : _authorization;
            HttpResponseMessage response;
            try
            {
                response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException e)
            {
                throw PlatformException.FromTransport(e);
            }

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw PlatformException.FromResponse((int)response.StatusCode, body);
            }
        }
    }
}
