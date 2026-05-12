using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JackLoggerClient;

namespace JackLogger.Services;

/// <summary>
/// Listens on a configurable TCP port and raises <see cref="EntryReceived"/> for each
/// newline-delimited JSON <see cref="LogEntry"/> received from any connected client.
/// Supports multiple concurrent clients and clean cancellation on shutdown.
/// </summary>
public sealed class TcpListenerService : IDisposable
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private int _port;
    private bool _disposed;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Raised on a background thread when a complete <see cref="LogEntry"/> is received.</summary>
    public event Action<LogEntry>? EntryReceived;

    /// <summary>Raised when the listening state changes.</summary>
    public event Action<bool>? ListeningStateChanged;

    /// <summary>Whether the listener is currently bound and accepting connections.</summary>
    public bool IsListening { get; private set; }

    /// <summary>The port currently (or last) configured.</summary>
    public int Port => _port;

    /// <summary>Initialises the service with the specified port.</summary>
    public TcpListenerService(int port = 5170) => _port = port;

    /// <summary>Starts listening on <paramref name="port"/>. Stops any existing listener first.</summary>
    public async Task StartAsync(int port, CancellationToken cancellationToken = default)
    {
        _port = port;
        await StartCoreAsync(cancellationToken);
    }

    /// <summary>Starts (or restarts) the listener on the last configured port.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
        => await StartCoreAsync(cancellationToken);

    /// <summary>Stops the listener and disconnects all clients.</summary>
    public async Task StopAsync()
    {
        _cts?.Cancel();
        try { _listener?.Stop(); } catch { }
        _listener = null;
        IsListening = false;
        ListeningStateChanged?.Invoke(false);
        await Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts?.Cancel();
        _cts?.Dispose();
        try { _listener?.Stop(); } catch { }
    }

    // -------------------------------------------------------------------------

    private async Task StartCoreAsync(CancellationToken externalToken)
    {
        await StopAsync();

        _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        var token = _cts.Token;

        try
        {
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            IsListening = true;
            ListeningStateChanged?.Invoke(true);

            _ = Task.Run(() => AcceptLoopAsync(token), token);
        }
        catch
        {
            IsListening = false;
            ListeningStateChanged?.Invoke(false);
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var client = await _listener!.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException) { break; }
            catch { /* transient accept error — keep listening */ }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using var _ = client;
        try
        {
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);

            while (!ct.IsCancellationRequested)
            {
                string? line;
                try { line = await reader.ReadLineAsync(ct); }
                catch (OperationCanceledException) { break; }
                catch { break; }

                if (line is null) break;
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    var entry = JsonSerializer.Deserialize<LogEntry>(line, _jsonOptions);
                    if (entry is not null)
                        EntryReceived?.Invoke(entry);
                }
                catch { /* malformed JSON — skip line */ }
            }
        }
        catch { /* client disconnected */ }
    }
}
