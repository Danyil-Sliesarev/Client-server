using System.ComponentModel.DataAnnotations;
using Booking.Services;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api;

[Microsoft.AspNetCore.Authorization.Authorize, ApiController, Route("api/bookings")]
public sealed class ReservationsController(ReservationService service) : ControllerBase
{
    [HttpGet]
    public Task<Page<ReservationView>> List(CancellationToken ct, [Range(1, 100000)] int page = 1,
        [Range(1, 100)] int pageSize = 12, [Range(1, int.MaxValue)] int? resourceId = null,
        [RegularExpression("pending|confirmed|cancelled")] string? status = null, string sort = "-start") =>
        service.ListAsync(Actor.From(User), page, pageSize, resourceId, status, sort, ct);

    [HttpGet("{id:int}")]
    public Task<ReservationView> Get(int id, CancellationToken ct) => service.GetAsync(id, Actor.From(User), ct);

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "client"), HttpPost]
    public async Task<ActionResult<ReservationView>> Create(ReservationInput input, CancellationToken ct)
    {
        var value = await service.CreateAsync(input, Actor.From(User), ct);
        return CreatedAtAction(nameof(Get), new { id = value.Id }, value);
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "client,admin"), HttpPut("{id:int}")]
    public Task<ReservationView> Update(int id, ReservationInput input, CancellationToken ct) =>
        service.UpdateAsync(id, input, Actor.From(User), ct);

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "manager,admin"), HttpPost("{id:int}/confirm")]
    public Task<ReservationView> Confirm(int id, CancellationToken ct) =>
        service.ConfirmAsync(id, Actor.From(User), ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await service.CancelAsync(id, Actor.From(User), ct);
        return NoContent();
    }
}


