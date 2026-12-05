using Booking.Api;
using Booking.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.Services;

public sealed class ReservationRepository(BookingDb db)
{
    public IQueryable<Reservation> Query() => db.Reservations.AsNoTracking().Include(b => b.Resource);
    public Task<Reservation?> EditAsync(int id, CancellationToken ct) =>
        db.Reservations.Include(b => b.Resource).SingleOrDefaultAsync(b => b.Id == id, ct);
    public Task<Resource?> ResourceAsync(int id, CancellationToken ct) => db.Resources.FindAsync([id], ct).AsTask();
    public void Add(Reservation value) => db.Reservations.Add(value);
    public void Queue(BookingNotice notice) => db.Notices.Add(notice);

    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw DomainError.Conflict("Бронювання змінилося. Оновіть сторінку.");
        }
        catch (DbUpdateException e) when (e.InnerException is SqliteException sql
            && sql.SqliteErrorCode == 19 && sql.Message.Contains("booking_overlap", StringComparison.Ordinal))
        {
            throw DomainError.Conflict("Цей часовий проміжок уже зайнятий.");
        }
    }
}

public sealed partial class ReservationService(ReservationRepository repository, TimeProvider time, AvailabilitySignals signals)
{
    public async Task<Page<ReservationView>> ListAsync(Actor actor, int page, int size,
        int? resourceId, string? status, string sort, CancellationToken ct)
    {
        var query = Visible(repository.Query(), actor);
        if (resourceId is int id) query = query.Where(b => b.ResourceId == id);
        if (status is not null) query = query.Where(b => b.Status == status);
        var ordered = sort switch
        {
            "start" => query.OrderBy(b => b.StartsAt),
            "-start" => query.OrderByDescending(b => b.StartsAt),
            _ => throw DomainError.Invalid("Невідомий порядок сортування.")
        };
        var count = await query.CountAsync(ct);
        var rows = await ordered.ThenBy(b => b.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(rows.Select(ReservationView.From).ToArray(), page, size, count);
    }

    private static IQueryable<Reservation> Visible(IQueryable<Reservation> query, Actor actor) => actor.Role switch
    {
        "admin" => query,
        "manager" => query.Where(b => b.Resource.OwnerId == actor.Id),
        _ => query.Where(b => b.ClientId == actor.Id)
    };

    private static void CheckVisible(Reservation item, Actor actor)
    {
        if (actor.Id != item.ClientId && !actor.CanManage(item.Resource.OwnerId))
            throw new DomainError(403, "Ви не маєте доступу до цього бронювання.");
    }

    public async Task<ReservationView> GetAsync(int id, Actor actor, CancellationToken ct)
    {
        var item = await repository.Query().SingleOrDefaultAsync(b => b.Id == id, ct)
            ?? throw DomainError.Missing("Бронювання не знайдено.");
        CheckVisible(item, actor);
        return ReservationView.From(item);
    }

    public async Task<Availability> AvailabilityAsync(int id, DateOnly day, CancellationToken ct)
    {
        if (await repository.ResourceAsync(id, ct) is null) throw DomainError.Missing("Ресурс не знайдено.");
        if (day.Year is < 2000 or > 2100) throw DomainError.Invalid("Некоректна дата.");
        var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = start.AddDays(1);
        var rows = await repository.Query()
            .Where(b => b.ResourceId == id && b.Status != "cancelled" && b.StartsAt < end && b.EndsAt > start)
            .OrderBy(b => b.StartsAt).Select(b => new { b.StartsAt, b.EndsAt }).ToListAsync(ct);
        return new(id, day, rows.Select(r => new Slot(
            DateTime.SpecifyKind(r.StartsAt < start ? start : r.StartsAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(r.EndsAt > end ? end : r.EndsAt, DateTimeKind.Utc))).ToArray());
    }

    public async Task<ReservationView> CreateAsync(ReservationInput input, Actor actor, CancellationToken ct)
    {
        ValidatePeriod(input);
        var resource = await repository.ResourceAsync(input.ResourceId, ct)
            ?? throw DomainError.Missing("Ресурс не знайдено.");
        var item = new Reservation { Resource = resource, ClientId = actor.Id };
        Apply(item, input);
        repository.Add(item);
        await repository.SaveAsync(ct);
        signals.Publish(item.ResourceId);
        return ReservationView.From(item);
    }

    public async Task<ReservationView> UpdateAsync(int id, ReservationInput input, Actor actor, CancellationToken ct)
    {
        var item = await EditAsync(id, actor, ct);
        if (item.Status != "pending") throw DomainError.Conflict("Змінити можна лише бронювання на розгляді.");
        ValidatePeriod(input);
        var oldResource = item.ResourceId;
        item.Resource = await repository.ResourceAsync(input.ResourceId, ct)
            ?? throw DomainError.Missing("Ресурс не знайдено.");
        Apply(item, input);
        await repository.SaveAsync(ct);
        signals.Publish(oldResource);
        if (item.ResourceId != oldResource) signals.Publish(item.ResourceId);
        return ReservationView.From(item);
    }

    public async Task<ReservationView> ConfirmAsync(int id, Actor actor, CancellationToken ct)
    {
        var item = await EditAsync(id, actor, ct);
        if (!actor.CanManage(item.Resource.OwnerId)) throw new DomainError(403, "Ви не керуєте цим ресурсом.");
        if (item.Status != "pending" || item.StartsAt <= time.GetUtcNow().UtcDateTime)
            throw DomainError.Conflict("Це бронювання вже не можна підтвердити.");
        item.Status = "confirmed";
        RecordChange(item, "confirmed");
        await repository.SaveAsync(ct);
        return ReservationView.From(item);
    }

    public async Task CancelAsync(int id, Actor actor, CancellationToken ct)
    {
        var item = await EditAsync(id, actor, ct);
        if (item.Status == "cancelled") return;
        if (item.StartsAt <= time.GetUtcNow().UtcDateTime)
            throw DomainError.Conflict("Бронювання вже розпочалося.");
        item.Status = "cancelled";
        RecordChange(item, "cancelled");
        await repository.SaveAsync(ct);
        signals.Publish(item.ResourceId);
    }

    partial void RecordChange(Reservation item, string status);

    private async Task<Reservation> EditAsync(int id, Actor actor, CancellationToken ct)
    {
        var item = await repository.EditAsync(id, ct) ?? throw DomainError.Missing("Бронювання не знайдено.");
        CheckVisible(item, actor);
        return item;
    }

    private void ValidatePeriod(ReservationInput input)
    {
        var now = time.GetUtcNow();
        if (input.StartsAt <= now || input.EndsAt > now.AddDays(90)
            || input.EndsAt <= input.StartsAt || input.EndsAt - input.StartsAt > TimeSpan.FromHours(8))
            throw DomainError.Invalid("Оберіть майбутній проміжок до 8 годин у межах наступних 90 днів.");
    }

    private static void Apply(Reservation item, ReservationInput input)
    {
        item.StartsAt = input.StartsAt.UtcDateTime;
        item.EndsAt = input.EndsAt.UtcDateTime;
        item.Note = input.Note?.Trim();
    }
}


