using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Booking.Data.Migrations;

[DbContext(typeof(BookingDb))]
[Migration("20261205162000_BookingOverlap")]
public sealed class BookingOverlap : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.Sql(Trigger("INSERT"));
        migration.Sql(Trigger("UPDATE OF ResourceId, StartsAt, EndsAt, Status"));
    }

    private static string Trigger(string action) => $"""
        CREATE TRIGGER booking_overlap_{action.Split(' ')[0].ToLowerInvariant()}
        BEFORE {action} ON Reservations
        WHEN NEW.Status <> 'cancelled' AND EXISTS (
            SELECT 1 FROM Reservations AS r
            WHERE r.ResourceId = NEW.ResourceId AND r.Id <> NEW.Id
              AND r.Status <> 'cancelled' AND r.StartsAt < NEW.EndsAt AND r.EndsAt > NEW.StartsAt
        )
        BEGIN
            SELECT RAISE(ABORT, 'booking_overlap');
        END;
        """;

    protected override void Down(MigrationBuilder migration)
    {
        migration.Sql("DROP TRIGGER booking_overlap_insert;");
        migration.Sql("DROP TRIGGER booking_overlap_update;");
    }
}
