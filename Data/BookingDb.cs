using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Booking.Data;

public sealed class Account
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "client";
    public string? PasswordHash { get; set; }
    public string? ExternalSubject { get; set; }
}

public sealed class Resource
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public Account Owner { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Description { get; set; } = "";
    public int HourlyPriceCents { get; set; }
    public string? PhotoKey { get; set; }
}

public sealed class Reservation
{
    public int Id { get; set; }
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;
    public int ClientId { get; set; }
    public Account Client { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string Status { get; set; } = "pending";
    public string? Note { get; set; }
}

public sealed class Review
{
    public int Id { get; set; }
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;
    public int AuthorId { get; set; }
    public Account Author { get; set; } = null!;
    public int Rating { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed partial class BookingDb(DbContextOptions<BookingDb> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>().HasIndex(a => a.Email).IsUnique();
        model.Entity<Account>().HasIndex(a => a.ExternalSubject).IsUnique();
        model.Entity<Resource>().HasOne(r => r.Owner).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Reservation>().HasOne(r => r.Resource).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Reservation>().HasOne(r => r.Client).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Review>().HasOne(r => r.Resource).WithMany();
        model.Entity<Review>().HasOne(r => r.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
        model.Entity<Review>().HasIndex(r => new { r.ResourceId, r.AuthorId }).IsUnique();
        ConfigureFeatures(model);
    }

    partial void ConfigureFeatures(ModelBuilder model);
}

public sealed class BookingDbFactory : IDesignTimeDbContextFactory<BookingDb>
{
    public BookingDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<BookingDb>().UseSqlite("Data Source=booking.db").Options);
}
