namespace ScmEvents.ServiceB;

public enum StoreStatus
{
    Ok,
    InvalidArgument,
    UnknownResource,
    UnknownReservation,
    DuplicateReservation,
    Insufficient
}

public readonly record struct StoreResult(
    StoreStatus Status,
    string ResourceId = "",
    int Seats = 0,
    int Remaining = 0,
    int Total = 0,
    string Message = "");

/// <summary>
/// In-memory capacity + reservation ledger. Every operation validates first and only then mutates,
/// all under one lock, so a rejected change never alters state.
/// </summary>
public sealed class CapacityStore
{
    private sealed record Reservation(string ResourceId, int Seats);

    private readonly object _gate = new();
    private readonly List<ResourceSeed> _seed;
    private readonly Dictionary<string, int> _total = new();
    private readonly Dictionary<string, int> _remaining = new();
    private readonly Dictionary<string, Reservation> _reservations = new();

    public CapacityStore(IEnumerable<ResourceSeed> seed)
    {
        _seed = seed.ToList();
        Reset();
    }

    public int Reset()
    {
        lock (_gate)
        {
            _total.Clear();
            _remaining.Clear();
            _reservations.Clear();
            foreach (var r in _seed)
            {
                _total[r.Id] = r.Capacity;
                _remaining[r.Id] = r.Capacity;
            }
            return _seed.Count;
        }
    }

    public StoreResult Get(string resourceId)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(resourceId) || !_total.ContainsKey(resourceId))
                return new(StoreStatus.UnknownResource, Message: $"Unknown resource '{resourceId}'.");
            return new(StoreStatus.Ok, resourceId, Remaining: _remaining[resourceId], Total: _total[resourceId]);
        }
    }

    public StoreResult Reserve(string bookingId, string resourceId, int seats)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(bookingId))
                return new(StoreStatus.InvalidArgument, Message: "booking_id is required.");
            if (seats < 1)
                return new(StoreStatus.InvalidArgument, Message: "seats must be at least 1.");
            if (string.IsNullOrWhiteSpace(resourceId) || !_total.ContainsKey(resourceId))
                return new(StoreStatus.UnknownResource, Message: $"Unknown resource '{resourceId}'.");
            if (_reservations.ContainsKey(bookingId))
                return new(StoreStatus.DuplicateReservation, Message: $"Booking '{bookingId}' already holds a reservation.");
            if (_remaining[resourceId] < seats)
                return new(StoreStatus.Insufficient,
                    Message: $"Insufficient capacity on '{resourceId}': requested {seats}, remaining {_remaining[resourceId]}.");

            _remaining[resourceId] -= seats;
            _reservations[bookingId] = new Reservation(resourceId, seats);
            return new(StoreStatus.Ok, resourceId, seats, _remaining[resourceId], _total[resourceId]);
        }
    }

    public StoreResult Adjust(string bookingId, int newSeats)
    {
        lock (_gate)
        {
            if (newSeats < 1)
                return new(StoreStatus.InvalidArgument, Message: "new_seats must be at least 1.");
            if (string.IsNullOrWhiteSpace(bookingId) || !_reservations.TryGetValue(bookingId, out var held))
                return new(StoreStatus.UnknownReservation, Message: $"No active reservation for booking '{bookingId}'.");

            var delta = newSeats - held.Seats;
            if (delta > _remaining[held.ResourceId])
                return new(StoreStatus.Insufficient,
                    Message: $"Insufficient capacity on '{held.ResourceId}': need {delta} more, remaining {_remaining[held.ResourceId]}.");

            _remaining[held.ResourceId] -= delta;
            _reservations[bookingId] = held with { Seats = newSeats };
            return new(StoreStatus.Ok, held.ResourceId, newSeats, _remaining[held.ResourceId], _total[held.ResourceId]);
        }
    }

    /// <summary>Releasing removes the reservation, so a second release finds nothing and is rejected.</summary>
    public StoreResult Release(string bookingId)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(bookingId) || !_reservations.TryGetValue(bookingId, out var held))
                return new(StoreStatus.UnknownReservation,
                    Message: $"No active reservation for booking '{bookingId}' (never reserved or already released).");

            _remaining[held.ResourceId] += held.Seats;
            _reservations.Remove(bookingId);
            return new(StoreStatus.Ok, held.ResourceId, 0, _remaining[held.ResourceId], _total[held.ResourceId]);
        }
    }
}
