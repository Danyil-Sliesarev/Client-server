using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Booking.Data;
using Booking.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RoleInput([Required, RegularExpression("admin|manager|client")] string Role);

[Authorize(Roles = "admin"), ApiController, Route("api/admin/users")]
public sealed class AdminController(BookingDb db, TimeProvider time) : ControllerBase
{
    [HttpGet]
    public async Task<Page<AccountView>> List(CancellationToken ct,
        [Range(1, 100000)] int page = 1, [Range(1, 100)] int pageSize = 25)
    {
        var users = await db.Accounts.AsNoTracking().OrderBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(users.Select(AccountView.From).ToArray(), page, pageSize, await db.Accounts.CountAsync(ct));
    }

    [HttpPut("{id:int}/role")]
    public async Task<AccountView> Update(int id, RoleInput input, CancellationToken ct)
    {
        var actor = Actor.From(User);
        if (id == actor.Id) throw DomainError.Invalid("Власну роль змінювати не можна.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await db.Accounts.AnyAsync(a => a.Id == actor.Id && a.Role == "admin", ct))
            throw new DomainError(403, "Недостатньо прав.");
        var account = await db.Accounts.FindAsync([id], ct) ?? throw DomainError.Missing("Користувача не знайдено.");
        if (account.Role != input.Role)
        {
            var now = time.GetUtcNow().UtcDateTime;
            account.Role = input.Role;
            await db.SaveChangesAsync(ct);
            await db.Sessions.Where(s => s.AccountId == id && s.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        }
        await tx.CommitAsync(ct);
        return AccountView.From(account);
    }
}
