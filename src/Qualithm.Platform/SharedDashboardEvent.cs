using Qualithm.Platform.Model;

namespace Qualithm.Platform;

/// <summary>
/// One event from a shared dashboard's stream, read with
/// <see cref="PlatformClient.StreamSharedDashboardEventsAsync"/>. Each variant is one SSE
/// <c>event:</c> name and wraps its <c>data:</c> as the generated model.
/// </summary>
public abstract record SharedDashboardEvent
{
    private protected SharedDashboardEvent(string? id) => Id = id;

    /// <summary>The frame's <c>id:</c> field, numbering this connection's events, or <c>null</c> when it has none.</summary>
    public string? Id { get; }

    /// <summary><c>sse:open</c>: the stream is open.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Open(StreamOpen Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary>
    /// <c>sse:gap</c>: a resumed stream missed events. It follows only a request that resumes with
    /// <c>Last-Event-ID</c>, which this client never sends, so it doesn't arrive here.
    /// </summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Gap(StreamGap Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary><c>sse:heartbeat</c>: the stream is alive; ignore it.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Heartbeat(StreamHeartbeat Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary><c>sse:keepalive</c>: keeps an idle connection open; ignore it.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Keepalive(StreamKeepalive Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary><c>sse:error</c>: the share link no longer resolves; <c>sse:close</c> follows.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Error(StreamError Data, string? Id = null) : SharedDashboardEvent(Id)
    {
        /// <summary>The payload's stable code. Branch on it, never on the message.</summary>
        public PlatformErrorCode Code => PlatformErrorCodes.Parse(Data.Code);
    }

    /// <summary><c>sse:close</c>: the stream ends; open a new one unless an <c>sse:error</c> came first.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Close(StreamClose Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary>
    /// <c>device.state</c>: one of the dashboard's devices came online, reported, or went offline.
    /// Offline, it carries only <c>DeviceId</c> and <c>Online</c>; the rest reads as <c>null</c>.
    /// </summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record DeviceState(SharedDeviceStateChange Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary><c>automation.run</c>: one of the dashboard's automations ran or changed status.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record AutomationRun(SharedAutomationRunChange Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary>An event this version doesn't know yet.</summary>
    /// <param name="Name">The SSE <c>event:</c> name.</param>
    /// <param name="Data">The raw <c>data:</c> field.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Unknown(string Name, string Data, string? Id = null) : SharedDashboardEvent(Id);

    /// <summary>Types one frame of a shared dashboard's stream.</summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The typed event.</returns>
    internal static SharedDashboardEvent From(ServerSentEvent frame) => frame.Name switch
    {
        "sse:open" => new Open(frame.Payload<StreamOpen>(), frame.Id),
        "sse:gap" => new Gap(frame.Payload<StreamGap>(), frame.Id),
        "sse:heartbeat" => new Heartbeat(frame.Payload<StreamHeartbeat>(), frame.Id),
        "sse:keepalive" => new Keepalive(frame.Payload<StreamKeepalive>(), frame.Id),
        "sse:error" => new Error(frame.Payload<StreamError>(), frame.Id),
        "sse:close" => new Close(frame.Payload<StreamClose>(), frame.Id),
        "device.state" => new DeviceState(frame.Payload<SharedDeviceStateChange>(), frame.Id),
        "automation.run" => new AutomationRun(frame.Payload<SharedAutomationRunChange>(), frame.Id),
        _ => new Unknown(frame.Name, frame.Data, frame.Id),
    };
}
