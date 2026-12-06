using System.Buffers;
using System.Globalization;
using System.Text;

namespace Qualithm.Platform;

/// <summary>
/// Reads Server-Sent Events frames from a body, per the WHATWG parsing rules: a leading BOM is
/// dropped; lines end in CRLF, LF or CR; a blank line dispatches; <c>:</c> starts a comment; one
/// space after a field's colon is dropped; a frame with no <c>data:</c> line is dropped, as is a
/// frame the body ends before dispatching.
/// </summary>
/// <param name="body">The response body.</param>
/// <param name="idleTimeout">How long one read waits for data before the stream fails.</param>
internal sealed class ServerSentEventReader(Stream body, TimeSpan idleTimeout)
{
    /// <summary>The longest line read; a longer one fails the stream.</summary>
    internal const int MaxLineBytes = 1024 * 1024;

    private readonly Stream _body = body;
    private readonly TimeSpan _idleTimeout = idleTimeout;
    private readonly byte[] _buffer = new byte[8192];
    private readonly ArrayBufferWriter<byte> _line = new();
    private int _start;
    private int _end;
    private bool _afterCr;
    private bool _firstLine = true;

    /// <summary>Reads the next frame.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The next frame, or <c>null</c> at the end of the body.</returns>
    /// <exception cref="PlatformException">When the connection fails, idles too long, or sends too long a line.</exception>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    internal async Task<ServerSentEvent?> ReadAsync(CancellationToken cancellationToken)
    {
        var name = "";
        string? id = null;
        StringBuilder? data = null;
        while (await ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (line.Length == 0)
            {
                if (data is not null)
                {
                    return new ServerSentEvent(name.Length == 0 ? "message" : name, data.ToString(), id);
                }

                // A frame with no data line is dropped.
                name = "";
                id = null;
                continue;
            }

            if (line[0] == ':')
            {
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            var field = colon < 0 ? line : line[..colon];
            var value = colon < 0 ? "" : line[(colon + 1)..];
            if (value.StartsWith(' '))
            {
                value = value[1..];
            }

            switch (field)
            {
                case "event":
                    name = value;
                    break;
                case "data":
                    data = data is null ? new StringBuilder(value) : data.Append('\n').Append(value);
                    break;
                case "id" when !value.Contains('\0', StringComparison.Ordinal):
                    id = value;
                    break;
                default:
                    // Unknown fields, such as retry, are ignored.
                    break;
            }
        }

        return null;
    }

    /// <summary>
    /// Reads one line without its ending. A CR ends the line at once, without waiting for the next
    /// byte, and an LF that follows it is skipped on the next read.
    /// </summary>
    /// <returns>The line, or <c>null</c> when the body ends before the line does.</returns>
    private async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        _line.ResetWrittenCount();
        while (true)
        {
            if (_start == _end && !await FillAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            if (_afterCr)
            {
                _afterCr = false;
                if (_buffer[_start] == (byte)'\n')
                {
                    _start++;
                    continue;
                }
            }

            var pending = _buffer.AsSpan(_start, _end - _start);
            var end = pending.IndexOfAny((byte)'\r', (byte)'\n');
            Append(end < 0 ? pending : pending[..end]);
            if (end < 0)
            {
                _start = _end;
                continue;
            }

            _afterCr = pending[end] == (byte)'\r';
            _start += end + 1;
            var line = Encoding.UTF8.GetString(_line.WrittenSpan);
            if (_firstLine)
            {
                _firstLine = false;
                line = line.StartsWith('\uFEFF') ? line[1..] : line;
            }

            return line;
        }
    }

    /// <summary>Builds the error for a stream that waited too long for data.</summary>
    /// <param name="timeout">How long it waited.</param>
    /// <param name="cause">The cancelled wait.</param>
    /// <returns>The error to raise.</returns>
    internal static PlatformException Idle(TimeSpan timeout, Exception cause) =>
        PlatformException.FromStream(
            string.Create(CultureInfo.InvariantCulture, $"no data for {timeout.TotalSeconds:0.###} seconds"),
            new TimeoutException("event stream idle", cause));

    /// <summary>Adds bytes to the line being read.</summary>
    private void Append(ReadOnlySpan<byte> bytes)
    {
        if (_line.WrittenCount + bytes.Length > MaxLineBytes)
        {
            throw PlatformException.FromStream("line longer than 1 MiB");
        }

        _line.Write(bytes);
    }

    /// <summary>Reads more of the body into the buffer.</summary>
    /// <returns><c>false</c> at the end of the body.</returns>
    private async Task<bool> FillAsync(CancellationToken cancellationToken)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        idle.CancelAfter(_idleTimeout);
        int read;
        try
        {
            read = await _body.ReadAsync(_buffer, idle.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or HttpRequestException or ObjectDisposedException)
        {
            // A cancelled read can surface as any of these, so the tokens say which it was.
            cancellationToken.ThrowIfCancellationRequested();
            throw idle.IsCancellationRequested ? Idle(_idleTimeout, e) : PlatformException.FromTransport(e);
        }

        _start = 0;
        _end = read;
        return read > 0;
    }
}
