using Booking.Data;
using Booking.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api;

public sealed partial class ResourcesController
{
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "admin,manager"), HttpPost("{id:int}/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PhotoStorage.Limit + 8192)]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.Limit)]
    public async Task<ResourceView> UploadPhoto(int id, IFormFile file, [FromServices] PhotoStorage photos,
        [FromServices] CatalogService catalog, [FromServices] BookingDb db, CancellationToken ct)
    {
        var item = await catalog.ManagedAsync(id, Actor.From(User), ct);
        item.PhotoKey = await photos.UploadAsync(file, ct);
        await db.SaveChangesAsync(ct);
        return ResourceView.From(item);
    }

    [HttpGet("{id:int}/photo")]
    public async Task<IActionResult> Photo(int id, [FromServices] PhotoStorage photos,
        [FromServices] BookingDb db, CancellationToken ct)
    {
        var key = await db.Resources.Where(r => r.Id == id).Select(r => r.PhotoKey).SingleOrDefaultAsync(ct)
            ?? throw DomainError.Missing("Фото не знайдено.");
        var photo = await photos.ReadAsync(key, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(photo.Bytes, photo.Type);
    }
}


