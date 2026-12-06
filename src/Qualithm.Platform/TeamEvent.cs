using Qualithm.Platform.Model;
using AutomationRunModel = Qualithm.Platform.Model.AutomationRun;

namespace Qualithm.Platform;

/// <summary>
/// One event from a team's stream, read with <see cref="PlatformClient.StreamEventsAsync"/>. Each
/// variant is one SSE <c>event:</c> name and wraps its <c>data:</c> as the generated model:
/// <code>
/// await foreach (var e in platform.StreamEventsAsync(teamId))
/// {
///     if (e is TeamEvent.DeviceState state) Console.WriteLine(state.Data.Online);
/// }
/// </code>
/// </summary>
public abstract record TeamEvent
{
    private protected TeamEvent(string? id) => Id = id;

    /// <summary>The frame's <c>id:</c> field, numbering this connection's events, or <c>null</c> when it has none.</summary>
    public string? Id { get; }

    /// <summary><c>sse:open</c>: the stream is open.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Open(StreamOpen Data, string? Id = null) : TeamEvent(Id);

    /// <summary>
    /// <c>sse:gap</c>: a resumed stream missed events. It follows only a request that resumes with
    /// <c>Last-Event-ID</c>, which this client never sends, so it doesn't arrive here.
    /// </summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Gap(StreamGap Data, string? Id = null) : TeamEvent(Id);

    /// <summary><c>sse:heartbeat</c>: the stream is alive; ignore it.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Heartbeat(StreamHeartbeat Data, string? Id = null) : TeamEvent(Id);

    /// <summary><c>sse:keepalive</c>: keeps an idle connection open; ignore it.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Keepalive(StreamKeepalive Data, string? Id = null) : TeamEvent(Id);

    /// <summary><c>sse:rotate</c>: the server ends the stream after <c>closeInMs</c>; open a new one.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Rotate(StreamRotate Data, string? Id = null) : TeamEvent(Id);

    /// <summary><c>sse:error</c>: the stream's credential or access no longer holds; <c>sse:close</c> follows.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Error(StreamError Data, string? Id = null) : TeamEvent(Id)
    {
        /// <summary>The payload's stable code. Branch on it, never on the message.</summary>
        public PlatformErrorCode Code => PlatformErrorCodes.Parse(Data.Code);
    }

    /// <summary><c>sse:close</c>: the stream ends; open a new one unless an <c>sse:error</c> came first.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Close(StreamClose Data, string? Id = null) : TeamEvent(Id);

    /// <summary>
    /// <c>device.state</c>: a device came online, reported, or went offline. Offline, it carries
    /// only <c>DeviceId</c> and <c>Online</c>; the rest reads as <c>null</c>.
    /// </summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record DeviceState(DeviceStateChange Data, string? Id = null) : TeamEvent(Id);

    /// <summary><c>automation.run</c>: an automation run started or changed status.</summary>
    /// <param name="Data">The event's payload.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record AutomationRun(AutomationRunModel Data, string? Id = null) : TeamEvent(Id);

    /// <summary>An event this version doesn't know yet.</summary>
    /// <param name="Name">The SSE <c>event:</c> name.</param>
    /// <param name="Data">The raw <c>data:</c> field.</param>
    /// <param name="Id">The frame's <c>id:</c> field.</param>
    public sealed record Unknown(string Name, string Data, string? Id = null) : TeamEvent(Id);

    /// <summary>Types one frame of a team's stream.</summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The typed event.</returns>
    internal static TeamEvent From(ServerSentEvent frame) => frame.Name switch
    {
        "sse:open" => new Open(frame.Payload<StreamOpen>(), frame.Id),
        "sse:gap" => new Gap(frame.Payload<StreamGap>(), frame.Id),
        "sse:heartbeat" => new Heartbeat(frame.Payload<StreamHeartbeat>(), frame.Id),
        "sse:keepalive" => new Keepalive(frame.Payload<StreamKeepalive>(), frame.Id),
        "sse:rotate" => new Rotate(frame.Payload<StreamRotate>(), frame.Id),
        "sse:error" => new Error(frame.Payload<StreamError>(), frame.Id),
        "sse:close" => new Close(frame.Payload<StreamClose>(), frame.Id),
        "device.state" => new DeviceState(frame.Payload<DeviceStateChange>(), frame.Id),
        "automation.run" => new AutomationRun(frame.Payload<AutomationRunModel>(), frame.Id),
        _ => new Unknown(frame.Name, frame.Data, frame.Id),
    };
}
