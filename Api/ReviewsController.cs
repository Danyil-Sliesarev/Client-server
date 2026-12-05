using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Booking.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReviewInput([Range(1, 5)] int Rating, [Required, StringLength(600, MinimumLength = 4)] string Text);

public sealed record ReviewView(int Id, string Author, int Rating, string Text, DateTime CreatedAt);

[ApiController, Route("api/resources/{resourceId:int}/reviews")]
public sealed class ReviewsController(BookingDb db, TimeProvider time) : ControllerBase
{
    [HttpGet]
    public Task<List<ReviewView>> List(int resourceId, CancellationToken ct) =>
        db.Reviews.AsNoTracking().Where(r => r.ResourceId == resourceId).OrderByDescending(r => r.Id).Take(50)
            .Select(r => new ReviewView(r.Id, r.Author.DisplayName, r.Rating, r.Text, r.CreatedAt)).ToListAsync(ct);

    [Authorize(Roles = "client"), HttpPost]
    public async Task<ActionResult<ReviewView>> Create(int resourceId, ReviewInput input, CancellationToken ct)
    {
        var actor = Actor.From(User);
        var now = time.GetUtcNow().UtcDateTime;
        if (input.Text.Trim().Length < 4) throw DomainError.Invalid("Відгук закороткий.");
        if (!await db.Reservations.AnyAsync(b => b.ClientId == actor.Id && b.ResourceId == resourceId
            && b.Status == "confirmed" && b.EndsAt <= now, ct))
            throw new DomainError(403, "Відгук доступний після завершеного підтвердженого бронювання.");
        var author = await db.Accounts.FindAsync([actor.Id], ct) ?? throw new DomainError(401, "Сеанс завершено.");
        var review = new Review { ResourceId = resourceId, Author = author, Rating = input.Rating,
            Text = input.Text.Trim(), CreatedAt = now };
        db.Reviews.Add(review);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            throw DomainError.Conflict("Ви вже залишили відгук про цей ресурс.");
        }
        return StatusCode(201, new ReviewView(review.Id, author.DisplayName, review.Rating, review.Text, now));
    }

    [Authorize, HttpDelete("{reviewId:int}")]
    public async Task<IActionResult> Delete(int resourceId, int reviewId, CancellationToken ct)
    {
        var actor = Actor.From(User);
        var review = await db.Reviews.SingleOrDefaultAsync(r => r.Id == reviewId && r.ResourceId == resourceId, ct)
            ?? throw DomainError.Missing("Відгук не знайдено.");
        if (actor.Role != "admin" && review.AuthorId != actor.Id) throw new DomainError(403, "Недостатньо прав.");
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
