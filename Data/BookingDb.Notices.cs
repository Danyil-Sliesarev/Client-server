using Microsoft.EntityFrameworkCore;

namespace Booking.Data;

public sealed class BookingNotice
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
    public int RecipientId { get; set; }
    public Account Recipient { get; set; } = null!;
    public string Event { get; set; } = "";
    public string? Message { get; set; }
    public DateTime? PublishedAt { get; set; }
}

public sealed partial class BookingDb
{
    public DbSet<BookingNotice> Notices => Set<BookingNotice>();

    partial void ConfigureFeatures(ModelBuilder model)
    {
        model.Entity<Reservation>().HasIndex(r => new { r.ResourceId, r.StartsAt })
            .HasDatabaseName("IX_Reservations_ResourceId_StartsAt");
        model.Entity<Reservation>().Property(r => r.Status).IsConcurrencyToken();
        model.Entity<BookingNotice>().HasOne(n => n.Recipient).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<BookingNotice>().HasIndex(n => n.PublishedAt);
        ConfigureSessions(model);
    }

    partial void ConfigureSessions(ModelBuilder model);
}
