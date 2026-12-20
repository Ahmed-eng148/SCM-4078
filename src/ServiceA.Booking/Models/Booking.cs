using System.ComponentModel.DataAnnotations;

namespace ScmEvents.ServiceA.Models;

public enum BookingStatus { Active, Cancelled }

public sealed record Booking(
    string Id,
    string ResourceId,
    string CustomerName,
    int Seats,
    BookingStatus Status,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed class BookingRequest
{
    [Required, StringLength(50, MinimumLength = 1)]
    public string? ResourceId { get; set; }

    [Required, StringLength(100, MinimumLength = 1)]
    public string? CustomerName { get; set; }

    /// <summary>Must be between 1 and the business-rule limit (3 seats per booking).</summary>
    [Range(1, int.MaxValue)]
    public int Seats { get; set; }
}
