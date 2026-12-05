using Booking.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api;

public sealed record NoticeView(int Id, int ReservationId, string Message, DateTime PublishedAt);

[Microsoft.AspNetCore.Authorization.Authorize, ApiController, Route("api/notices")]
public sealed class NoticesController(BookingDb db) : ControllerBase
{
    [HttpGet]
    public Task<List<NoticeView>> List(CancellationToken ct)
    {
        var actor = Actor.From(User);
        return db.Notices.AsNoTracking().Where(n => n.RecipientId == actor.Id && n.PublishedAt != null)
            .OrderByDescending(n => n.Id).Take(30)
            .Select(n => new NoticeView(n.Id, n.ReservationId, n.Message!, n.PublishedAt!.Value))
            .ToListAsync(ct);
    }
}

