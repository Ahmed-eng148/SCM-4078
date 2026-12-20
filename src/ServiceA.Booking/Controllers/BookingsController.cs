using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScmEvents.ServiceA.Models;
using ScmEvents.ServiceA.Services;

namespace ScmEvents.ServiceA.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
public sealed class BookingsController : ControllerBase
{
    private readonly BookingService _svc;
    public BookingsController(BookingService svc) => _svc = svc;

    /// <summary>Create a booking (any authenticated user).</summary>
    [HttpPost("api/bookings")]
    [ProducesResponseType(typeof(Booking), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create([FromBody] BookingRequest req, CancellationToken ct)
    {
        var r = await _svc.CreateAsync(req, ct);
        return r.Outcome == Outcome.Ok
            ? CreatedAtAction(nameof(Get), new { id = r.Booking!.Id }, r.Booking)
            : Fail(r);
    }

    /// <summary>Get a booking by ID (any authenticated user).</summary>
    [HttpGet("api/bookings/{id}")]
    [ProducesResponseType(typeof(Booking), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult Get(string id)
    {
        var r = _svc.Get(id);
        return r.Outcome == Outcome.Ok ? Ok(r.Booking) : Fail(r);
    }

    /// <summary>Update seats/customer of an active booking (admin only).</summary>
    [HttpPut("api/bookings/{id}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(Booking), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(string id, [FromBody] BookingRequest req, CancellationToken ct)
    {
        var r = await _svc.UpdateAsync(id, req, ct);
        return r.Outcome == Outcome.Ok ? Ok(r.Booking) : Fail(r);
    }

    /// <summary>Cancel a booking and release its seats (admin only).</summary>
    [HttpDelete("api/bookings/{id}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(string id, CancellationToken ct)
    {
        var r = await _svc.CancelAsync(id, ct);
        return r.Outcome == Outcome.Ok ? NoContent() : Fail(r);
    }

    /// <summary>Reset bookings and capacities to the initial configuration (admin only).</summary>
    [HttpPost("api/admin/reset")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        var r = await _svc.ResetAsync(ct);
        return r.Outcome == Outcome.Ok ? NoContent() : Fail(r);
    }

    private IActionResult Fail(OpResult r) => r.Outcome switch
    {
        Outcome.NotFound => Problem(detail: r.Message, statusCode: StatusCodes.Status404NotFound, title: "Not Found"),
        Outcome.Invalid => Problem(detail: r.Message, statusCode: StatusCodes.Status400BadRequest, title: "Invalid request"),
        Outcome.Conflict => Problem(detail: r.Message, statusCode: StatusCodes.Status409Conflict, title: "Conflict"),
        _ => Problem(detail: r.Message, statusCode: StatusCodes.Status503ServiceUnavailable, title: "Service unavailable")
    };
}
