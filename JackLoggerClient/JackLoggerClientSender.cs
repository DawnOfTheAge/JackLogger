using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;

namespace JackLoggerClient;

/// <summary>
/// Background singleton that dequeues <see cref="LogEntry"/> items from an unbounded channel
/// and transmits them as UTF-8 JSON lines over a persistent TCP connection.
/// Transmission errors are silently swallowed so the caller is never blocked.
/// </summary>
internal static class JackLoggerClientSender
{
    private static readonly Channel<LogEntry> _channel =
        Channel.CreateUnbounded<LogEntry>(new UnboundedChannelOptions { SingleReader = true });

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    static JackLoggerClientSender()
    {
        var thread = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "JackLoggerClient.Sender"
        };
        thread.Start();
    }

    /// <summary>Enqueues a log entry for asynchronous fire-and-forget transmission.</summary>
    internal static void Enqueue(LogEntry entry) =>
        _channel.Writer.TryWrite(entry);

    private static void WorkerLoop()
    {
        TcpClient? client = null;
        NetworkStream? stream = null;

        while (true)
        {
            try
            {
                var entry = _channel.Reader.ReadAsync().AsTask().GetAwaiter().GetResult();

                EnsureConnected(ref client, ref stream);
                if (stream is null) continue;

                var json = JsonSerializer.Serialize(entry, _jsonOptions);
                var bytes = Encoding.UTF8.GetBytes(json + "\n");
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            }
            catch
            {
                // Silently discard errors; reset connection for next attempt
                try { stream?.Dispose(); } catch { }
                try { client?.Dispose(); } catch { }
                client = null;
                stream = null;
            }
        }
    }

    private static void EnsureConnected(ref TcpClient? client, ref NetworkStream? stream)
    {
        if (client is { Connected: true }) return;

        try
        {
            client?.Dispose();
            client = new TcpClient();
            client.Connect(JackLoggerClientConfig.Host, JackLoggerClientConfig.Port);
            stream = client.GetStream();
        }
        catch
        {
            client = null;
            stream = null;
        }
    }
}
