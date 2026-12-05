using Booking.Data;
using Microsoft.EntityFrameworkCore;

namespace Booking.Services;

public sealed class CatalogRepository(BookingDb db)
{
    public IQueryable<Resource> Query() => db.Resources.AsNoTracking().Include(r => r.Owner);
}

public sealed class CatalogService(CatalogRepository repository)
{
    public Task<int> CountAsync(CancellationToken ct) => repository.Query().CountAsync(ct);
}
