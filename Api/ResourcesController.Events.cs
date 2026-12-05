using Booking.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Booking.Api;

public sealed partial class ResourcesController
{
    [HttpGet("{id:int}/events"), EnableRateLimiting("events"), ApiExplorerSettings(IgnoreApi = true)]
    public async Task Events(int id, [FromServices] AvailabilitySignals signals,
        [FromServices] CatalogService catalog, CancellationToken ct)
    {
        await catalog.GetAsync(id, ct);
        using var subscription = signals.Subscribe(id);
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Accel-Buffering"] = "no";
        try
        {
            await Send("event: availability\ndata: {}\n\n");
            while (!ct.IsCancellationRequested)
            {
                using var heartbeat = CancellationTokenSource.CreateLinkedTokenSource(ct);
                heartbeat.CancelAfter(TimeSpan.FromSeconds(15));
                try
                {
                    await subscription.Changes.Reader.ReadAsync(heartbeat.Token);
                    await Send("event: availability\ndata: {}\n\n");
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    await Send(": heartbeat\n\n");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }

        async Task Send(string text)
        {
            await Response.WriteAsync(text, ct);
            await Response.Body.FlushAsync(ct);
        }
    }
}
