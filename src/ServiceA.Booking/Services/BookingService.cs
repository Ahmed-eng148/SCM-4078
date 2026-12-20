using System.Collections.Concurrent;
using Grpc.Core;
using ScmEvents.Capacity.Contracts;
using ScmEvents.ServiceA.Models;

namespace ScmEvents.ServiceA.Services;

public enum Outcome { Ok, NotFound, Invalid, Conflict, Unavailable }

public sealed record OpResult(Outcome Outcome, string Message = "", Booking? Booking = null, int Remaining = -1);

public sealed class BookingService
{
    private static readonly TimeSpan GrpcTimeout = TimeSpan.FromSeconds(3);

    private readonly CapacityService.CapacityServiceClient _capacity;
    private readonly BookingEventHub _events;
    private readonly int _maxSeats;
    private readonly ILogger<BookingService> _log;
    private readonly ConcurrentDictionary<string, Booking> _bookings = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BookingService(
        CapacityService.CapacityServiceClient capacity,
        BookingEventHub events,
        AssignmentConfig cfg,
        ILogger<BookingService> log)
    {
        _capacity = capacity;
        _events = events;
        _maxSeats = cfg.BusinessRuleLimit;
        _log = log;
    }

    public OpResult Get(string id) =>
        _bookings.TryGetValue(id, out var b)
            ? new OpResult(Outcome.Ok, Booking: b)
            : new OpResult(Outcome.NotFound, $"Booking '{id}' not found.");

    public async Task<OpResult> CreateAsync(BookingRequest req, CancellationToken ct)
    {
        if (Validate(req) is { } invalid) return invalid;

        await _gate.WaitAsync(ct);
        try
        {
            var id = Guid.NewGuid().ToString("N");
            ChangeReply reply;
            try
            {
                reply = await _capacity.ReserveAsync(
                    new ReserveRequest { BookingId = id, ResourceId = req.ResourceId!.Trim(), Seats = req.Seats },
                    deadline: DateTime.UtcNow.Add(GrpcTimeout), cancellationToken: ct);
            }
            catch (RpcException ex) { return MapFailure(ex, unknownIsInvalid: true); }

            var booking = new Booking(id, reply.ResourceId, req.CustomerName!.Trim(), req.Seats,
                BookingStatus.Active, DateTime.UtcNow, null);
            _bookings[id] = booking;

            await TryPublishAsync(new BookingEvent(id, reply.ResourceId, "BookingCreated", reply.Remaining, DateTime.UtcNow), ct);
            return new OpResult(Outcome.Ok, Booking: booking, Remaining: reply.Remaining);
        }
        finally { _gate.Release(); }
    }

    public async Task<OpResult> UpdateAsync(string id, BookingRequest req, CancellationToken ct)
    {
        if (Validate(req) is { } invalid) return invalid;

        await _gate.WaitAsync(ct);
        try
        {
            if (!_bookings.TryGetValue(id, out var existing))
                return new OpResult(Outcome.NotFound, $"Booking '{id}' not found.");
            if (existing.Status == BookingStatus.Cancelled)
                return new OpResult(Outcome.Conflict, "A cancelled booking cannot be updated.");
            if (!string.Equals(existing.ResourceId, req.ResourceId!.Trim(), StringComparison.Ordinal))
                return new OpResult(Outcome.Invalid, "resourceId of an existing booking cannot be changed.");

            ChangeReply reply;
            try
            {
                reply = await _capacity.AdjustAsync(
                    new AdjustRequest { BookingId = id, NewSeats = req.Seats },
                    deadline: DateTime.UtcNow.Add(GrpcTimeout), cancellationToken: ct);
            }
            catch (RpcException ex) { return MapFailure(ex, unknownIsInvalid: false); }

            var updated = existing with { CustomerName = req.CustomerName!.Trim(), Seats = req.Seats, UpdatedAtUtc = DateTime.UtcNow };
            _bookings[id] = updated;

            await TryPublishAsync(new BookingEvent(id, existing.ResourceId, "BookingUpdated", reply.Remaining, DateTime.UtcNow), ct);
            return new OpResult(Outcome.Ok, Booking: updated, Remaining: reply.Remaining);
        }
        finally { _gate.Release(); }
    }

    public async Task<OpResult> CancelAsync(string id, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (!_bookings.TryGetValue(id, out var existing))
                return new OpResult(Outcome.NotFound, $"Booking '{id}' not found.");
            if (existing.Status == BookingStatus.Cancelled)
                return new OpResult(Outcome.Conflict, "Booking is already cancelled.");

            ChangeReply reply;
            try
            {
                reply = await _capacity.ReleaseAsync(
                    new ReleaseRequest { BookingId = id },
                    deadline: DateTime.UtcNow.Add(GrpcTimeout), cancellationToken: ct);
            }
            catch (RpcException ex) { return MapFailure(ex, unknownIsInvalid: false); }

            var cancelled = existing with { Status = BookingStatus.Cancelled, UpdatedAtUtc = DateTime.UtcNow };
            _bookings[id] = cancelled;

            await TryPublishAsync(new BookingEvent(id, existing.ResourceId, "BookingCancelled", reply.Remaining, DateTime.UtcNow), ct);
            return new OpResult(Outcome.Ok, Booking: cancelled, Remaining: reply.Remaining);
        }
        finally { _gate.Release(); }
    }

    public async Task<OpResult> ResetAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            try
            {
                await _capacity.ResetAsync(new ResetRequest(), deadline: DateTime.UtcNow.Add(GrpcTimeout), cancellationToken: ct);
            }
            catch (RpcException ex) { return MapFailure(ex, unknownIsInvalid: false); }

            _bookings.Clear();
            return new OpResult(Outcome.Ok, "Reset complete.");
        }
        finally { _gate.Release(); }
    }

    private async Task TryPublishAsync(BookingEvent evt, CancellationToken ct)
    {
        try { await _events.PublishAsync(evt, ct); }
        catch (Exception ex) { _log.LogWarning(ex, "Failed to publish WebSocket event {EventType} for {Id}", evt.EventType, evt.TransactionId); }
    }

    private OpResult? Validate(BookingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.ResourceId))
            return new OpResult(Outcome.Invalid, "resourceId is required.");
        if (string.IsNullOrWhiteSpace(req.CustomerName))
            return new OpResult(Outcome.Invalid, "customerName is required.");
        if (req.Seats <= 0)
            return new OpResult(Outcome.Invalid, "seats must be positive.");
        if (req.Seats > _maxSeats)
            return new OpResult(Outcome.Invalid, $"seats cannot exceed {_maxSeats} (assignment rule).");
        return null;
    }

    private static OpResult MapFailure(RpcException ex, bool unknownIsInvalid) => ex.StatusCode switch
    {
        StatusCode.NotFound => new OpResult(unknownIsInvalid ? Outcome.Invalid : Outcome.NotFound, ex.Status.Detail),
        StatusCode.FailedPrecondition => new OpResult(Outcome.Conflict, ex.Status.Detail),
        StatusCode.InvalidArgument => new OpResult(Outcome.Invalid, ex.Status.Detail),
        _ => new OpResult(Outcome.Unavailable, $"Capacity service unavailable ({ex.StatusCode}).")
    };
}
