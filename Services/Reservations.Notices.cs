using Booking.Data;

namespace Booking.Services;

public sealed partial class ReservationService
{
    partial void RecordChange(Reservation item, string status) =>
        repository.Queue(new BookingNotice
        {
            Reservation = item,
            RecipientId = item.ClientId,
            Event = status
        });
}
