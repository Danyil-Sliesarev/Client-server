using Microsoft.EntityFrameworkCore;

namespace Booking.Data;

public sealed class LoginSession
{
    public Guid Id { get; set; }
    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public string RefreshHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public sealed partial class BookingDb
{
    public DbSet<LoginSession> Sessions => Set<LoginSession>();
    partial void ConfigureSessions(ModelBuilder model) =>
        model.Entity<LoginSession>().HasIndex(s => s.RefreshHash).IsUnique();
}
