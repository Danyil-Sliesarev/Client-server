using Booking.Api;
using Booking.Data;
using Microsoft.EntityFrameworkCore;

namespace Booking.Services;

public sealed class CatalogRepository(BookingDb db)
{
    public IQueryable<Resource> Query() => db.Resources.AsNoTracking().Include(r => r.Owner);
    public Task<Resource?> EditAsync(int id, CancellationToken ct) =>
        db.Resources.Include(r => r.Owner).SingleOrDefaultAsync(r => r.Id == id, ct);
    public Task<Account> OwnerAsync(int id, CancellationToken ct) => db.Accounts.SingleAsync(a => a.Id == id, ct);
    public Task<bool> HasHistoryAsync(int id, CancellationToken ct) =>
        db.Reservations.AnyAsync(b => b.ResourceId == id, ct);

    public void Add(Resource item) => db.Resources.Add(item);
    public void Remove(Resource item) => db.Resources.Remove(item);
    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public sealed class CatalogService(CatalogRepository repository)
{
    public async Task<Page<ResourceView>> ListAsync(int page, int size, string? type, string? q, string sort, CancellationToken ct)
    {
        var query = repository.Query();
        if (type is not null) query = query.Where(r => r.Type == type);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var text = q.Trim();
            query = query.Where(r => r.Name.Contains(text) || r.Description.Contains(text));
        }

        var count = await query.CountAsync(ct);
        var ordered = sort switch
        {
            "price" => query.OrderBy(r => r.HourlyPriceCents),
            "-price" => query.OrderByDescending(r => r.HourlyPriceCents),
            "name" => query.OrderBy(r => r.Name),
            _ => throw DomainError.Invalid("Невідомий порядок сортування.")
        };
        var rows = await ordered.ThenBy(r => r.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(rows.Select(ResourceView.From).ToArray(), page, size, count);
    }

    public async Task<ResourceView> GetAsync(int id, CancellationToken ct) =>
        ResourceView.From(await repository.Query().SingleOrDefaultAsync(r => r.Id == id, ct)
            ?? throw DomainError.Missing("Ресурс не знайдено."));

    public async Task<ResourceView> CreateAsync(ResourceInput input, Actor actor, CancellationToken ct)
    {
        var item = new Resource { Owner = await repository.OwnerAsync(actor.Id, ct) };
        Apply(item, input);
        repository.Add(item);
        await repository.SaveAsync(ct);
        return ResourceView.From(item);
    }

    public async Task<Resource> ManagedAsync(int id, Actor actor, CancellationToken ct)
    {
        var item = await repository.EditAsync(id, ct) ?? throw DomainError.Missing("Ресурс не знайдено.");
        if (!actor.CanManage(item.OwnerId)) throw new DomainError(403, "Ви не керуєте цим ресурсом.");
        return item;
    }

    public async Task<ResourceView> UpdateAsync(int id, ResourceInput input, Actor actor, CancellationToken ct)
    {
        var item = await ManagedAsync(id, actor, ct);
        Apply(item, input);
        await repository.SaveAsync(ct);
        return ResourceView.From(item);
    }

    public async Task DeleteAsync(int id, Actor actor, CancellationToken ct)
    {
        var item = await ManagedAsync(id, actor, ct);
        if (await repository.HasHistoryAsync(id, ct)) throw DomainError.Conflict("Ресурс має історію бронювань.");
        repository.Remove(item);
        await repository.SaveAsync(ct);
    }

    private static void Apply(Resource item, ResourceInput input)
    {
        if (input.Name.Trim().Length < 2 || input.Description.Trim().Length < 4)
            throw DomainError.Invalid("Назва й опис закороткі.");
        item.Name = input.Name.Trim();
        item.Type = input.Type;
        item.Description = input.Description.Trim();
        item.HourlyPriceCents = input.HourlyPriceCents;
    }
}
