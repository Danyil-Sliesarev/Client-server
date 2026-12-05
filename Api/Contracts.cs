using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Booking.Data;

namespace Booking.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ResourceInput(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Required, RegularExpression("room|desk|equipment")] string Type,
    [Required, StringLength(1000, MinimumLength = 4)] string Description,
    [Range(0, 10000000)] int HourlyPriceCents);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReservationInput(
    [Range(1, int.MaxValue)] int ResourceId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    [StringLength(300)] string? Note);

public sealed record ResourceView(int Id, string Name, string Type, string Description,
    int HourlyPriceCents, int OwnerId, string OwnerName, string? PhotoUrl)
{
    public static ResourceView From(Resource value) =>
        new(value.Id, value.Name, value.Type, value.Description, value.HourlyPriceCents,
            value.OwnerId, value.Owner.DisplayName, value.PhotoKey is null ? null : $"/api/resources/{value.Id}/photo");
}

public sealed record ResourceSummary(int Id, string Name, string Type);
public sealed record ReservationView(int Id, ResourceSummary Resource, int ClientId,
    DateTime StartsAt, DateTime EndsAt, string Status, string? Note)
{
    public static ReservationView From(Reservation value) =>
        new(value.Id, new(value.ResourceId, value.Resource.Name, value.Resource.Type), value.ClientId,
            DateTime.SpecifyKind(value.StartsAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(value.EndsAt, DateTimeKind.Utc), value.Status, value.Note);
}

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);
public sealed record Slot(DateTime StartsAt, DateTime EndsAt);
public sealed record Availability(int ResourceId, DateOnly Day, IReadOnlyList<Slot> Occupied);
public sealed class DomainError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
    public static DomainError Missing(string message) => new(404, message);
    public static DomainError Conflict(string message) => new(409, message);
    public static DomainError Invalid(string message) => new(400, message);
}

public sealed record Actor(int Id, string Role)
{
    public static Actor From(System.Security.Claims.ClaimsPrincipal user) =>
        new(int.Parse(user.FindFirst("sub")!.Value, System.Globalization.CultureInfo.InvariantCulture),
            user.FindFirst("role")!.Value);
    public bool CanManage(int owner) => Role == "admin" || Role == "manager" && Id == owner;
}



