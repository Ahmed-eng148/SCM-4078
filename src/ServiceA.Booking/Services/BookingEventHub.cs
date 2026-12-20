using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ScmEvents.ServiceA.Services;

public sealed record BookingEvent(
    string TransactionId,
    string ResourceId,
    string EventType,
    int RemainingCapacity,
    DateTime OccurredAtUtc);

public sealed class BookingEventHub
{
    private readonly ConcurrentDictionary<Guid, ClientSub> _clients = new();

    public Guid Register(WebSocket socket)
    {
        var id = Guid.NewGuid();
        _clients[id] = new ClientSub(socket);
        return id;
    }

    public bool Subscribe(Guid id, string resourceId)
    {
        if (!_clients.TryGetValue(id, out var sub)) return false;
        sub.Resources.Add(resourceId.Trim());
        return true;
    }

    public async Task UnregisterAsync(Guid id)
    {
        if (_clients.TryRemove(id, out var sub) && sub.Socket.State == WebSocketState.Open)
        {
            try { await sub.Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None); }
            catch { }
        }
    }

    public async Task PublishAsync(BookingEvent evt, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(new
        {
            type = "event",
            transactionId = evt.TransactionId,
            resourceId = evt.ResourceId,
            eventType = evt.EventType,
            remainingCapacity = evt.RemainingCapacity,
            occurredAtUtc = evt.OccurredAtUtc
        });
        var bytes = Encoding.UTF8.GetBytes(payload);
        var seg = new ArraySegment<byte>(bytes);

        foreach (var kv in _clients.ToArray())
        {
            var sub = kv.Value;
            if (sub.Socket.State != WebSocketState.Open) continue;
            if (sub.Resources.Count > 0 && !sub.Resources.Contains(evt.ResourceId)) continue;

            try { await sub.Socket.SendAsync(seg, WebSocketMessageType.Text, true, ct); }
            catch { }
        }
    }

    private sealed class ClientSub
    {
        public WebSocket Socket { get; }
        public HashSet<string> Resources { get; } = new(StringComparer.OrdinalIgnoreCase);
        public ClientSub(WebSocket socket) => Socket = socket;
    }
}
