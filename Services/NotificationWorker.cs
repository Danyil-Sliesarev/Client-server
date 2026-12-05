using Booking.Data;
using Microsoft.EntityFrameworkCore;

namespace Booking.Services;

public sealed class NotificationWorker(IServiceScopeFactory scopeFactory, TimeProvider time,
    ILogger<NotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<BookingDb>();
                var pending = await db.Notices.Where(n => n.PublishedAt == null)
                    .OrderBy(n => n.Id).Take(25).ToListAsync(stoppingToken);
                foreach (var task in pending)
                {
                    task.Message = task.Event == "confirmed"
                        ? $"Бронювання №{task.ReservationId} підтверджено."
                        : $"Бронювання №{task.ReservationId} скасовано.";
                    task.PublishedAt = time.GetUtcNow().UtcDateTime;
                }
                if (pending.Count != 0) await db.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Unable to publish booking notices. Pending records will be retried.");
            }
        }
    }
}
