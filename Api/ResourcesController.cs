using System.ComponentModel.DataAnnotations;
using Booking.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Booking.Api;

[ApiController, Route("api/resources")]
public sealed partial class ResourcesController(CatalogService service, ReservationService reservations) : ControllerBase
{
    [HttpGet]
    public Task<Page<ResourceView>> List(CancellationToken ct, [Range(1, 100000)] int page = 1,
        [Range(1, 100)] int pageSize = 12, [RegularExpression("room|desk|equipment")] string? type = null,
        [StringLength(100)] string? q = null, string sort = "name") =>
        service.ListAsync(page, pageSize, type, q, sort, ct);

    [HttpGet("{id:int}")]
    public Task<ResourceView> Get(int id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpGet("{id:int}/availability")]
    public Task<Availability> Availability(int id, [BindRequired] DateOnly day, CancellationToken ct) =>
        reservations.AvailabilityAsync(id, day, ct);

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "admin,manager"), HttpPost]
    public async Task<ActionResult<ResourceView>> Create(ResourceInput input, CancellationToken ct)
    {
        var value = await service.CreateAsync(input, Actor.From(User), ct);
        return CreatedAtAction(nameof(Get), new { id = value.Id }, value);
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "admin,manager"), HttpPut("{id:int}")]
    public Task<ResourceView> Update(int id, ResourceInput input, CancellationToken ct) =>
        service.UpdateAsync(id, input, Actor.From(User), ct);

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "admin,manager"), HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await service.DeleteAsync(id, Actor.From(User), ct);
        return NoContent();
    }
}


