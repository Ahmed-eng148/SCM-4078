using Grpc.Core;
using ScmEvents.Capacity.Contracts;

namespace ScmEvents.ServiceB;

public sealed class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private readonly CapacityStore _store;
    private readonly ILogger<CapacityGrpcService> _log;

    public CapacityGrpcService(CapacityStore store, ILogger<CapacityGrpcService> log)
    {
        _store = store;
        _log = log;
    }

    public override Task<AvailabilityReply> GetAvailability(AvailabilityRequest request, ServerCallContext context)
    {
        var r = Check(_store.Get(request.ResourceId));
        return Task.FromResult(new AvailabilityReply { ResourceId = r.ResourceId, Total = r.Total, Remaining = r.Remaining });
    }

    public override Task<ChangeReply> Reserve(ReserveRequest request, ServerCallContext context)
    {
        var r = Check(_store.Reserve(request.BookingId, request.ResourceId, request.Seats));
        _log.LogInformation("Reserve {Booking} {Resource} x{Seats} -> remaining {Remaining}", request.BookingId, r.ResourceId, r.Seats, r.Remaining);
        return Task.FromResult(ToReply(request.BookingId, r));
    }

    public override Task<ChangeReply> Adjust(AdjustRequest request, ServerCallContext context)
    {
        var r = Check(_store.Adjust(request.BookingId, request.NewSeats));
        _log.LogInformation("Adjust {Booking} -> {Seats} seats, remaining {Remaining}", request.BookingId, r.Seats, r.Remaining);
        return Task.FromResult(ToReply(request.BookingId, r));
    }

    public override Task<ChangeReply> Release(ReleaseRequest request, ServerCallContext context)
    {
        var r = Check(_store.Release(request.BookingId));
        _log.LogInformation("Release {Booking} -> remaining {Remaining}", request.BookingId, r.Remaining);
        return Task.FromResult(ToReply(request.BookingId, r));
    }

    public override Task<ResetReply> Reset(ResetRequest request, ServerCallContext context)
    {
        _log.LogWarning("Reset requested: restoring seed capacities");
        return Task.FromResult(new ResetReply { Resources = _store.Reset() });
    }

    private static ChangeReply ToReply(string bookingId, StoreResult r) => new()
    {
        BookingId = bookingId,
        ResourceId = r.ResourceId,
        Seats = r.Seats,
        Remaining = r.Remaining
    };

    private static StoreResult Check(StoreResult r)
    {
        if (r.Status == StoreStatus.Ok) return r;
        var code = r.Status switch
        {
            StoreStatus.InvalidArgument => StatusCode.InvalidArgument,
            StoreStatus.UnknownResource => StatusCode.NotFound,
            StoreStatus.UnknownReservation => StatusCode.NotFound,
            StoreStatus.DuplicateReservation => StatusCode.AlreadyExists,
            StoreStatus.Insufficient => StatusCode.FailedPrecondition,
            _ => StatusCode.Internal
        };
        throw new RpcException(new Status(code, r.Message));
    }
}
