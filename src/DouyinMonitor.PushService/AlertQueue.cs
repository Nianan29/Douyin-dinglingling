using System.Threading.Channels;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.PushService;

/// <summary>
/// Bounded message queue for alert events.
/// Uses Channel&lt;T&gt; with DropOldest overflow policy to prevent backpressure.
/// </summary>
public class AlertQueue
{
    private readonly Channel<AlertEvent> _channel;

    public int CurrentLength => _channel.Reader.Count;

    public AlertQueue(int capacity = 100)
    {
        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        };
        _channel = Channel.CreateBounded<AlertEvent>(options);
    }

    /// <summary>
    /// Enqueue an alert event. With DropOldest mode this should always succeed
    /// once the writer is open; older entries are silently dropped by the
    /// channel itself when the queue is full. Returns false only if the writer
    /// is closed.
    /// </summary>
    public bool Enqueue(AlertEvent alertEvent)
    {
        return _channel.Writer.TryWrite(alertEvent);
    }

    /// <summary>Read all pending alerts (for persistence on shutdown).</summary>
    public List<AlertEvent> DrainPending()
    {
        var pending = new List<AlertEvent>();
        while (_channel.Reader.TryRead(out var alert))
            pending.Add(alert);
        return pending;
    }

    public ChannelReader<AlertEvent> Reader => _channel.Reader;
    public ChannelWriter<AlertEvent> Writer => _channel.Writer;
}
