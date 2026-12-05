using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Booking.Services;

public sealed class AvailabilitySignals
{
    private readonly ConcurrentDictionary<Guid, Subscription> subscriptions = new();

    public Subscription Subscribe(int resourceId)
    {
        var id = Guid.NewGuid();
        var subscription = new Subscription(resourceId, () => subscriptions.TryRemove(id, out _));
        subscriptions[id] = subscription;
        return subscription;
    }

    public void Publish(int resourceId)
    {
        foreach (var subscription in subscriptions.Values)
            if (subscription.ResourceId == resourceId) subscription.Changes.Writer.TryWrite(true);
    }

    public sealed class Subscription(int resourceId, Action close) : IDisposable
    {
        public int ResourceId { get; } = resourceId;
        public Channel<bool> Changes { get; } = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
        {
            SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest
        });
        public void Dispose()
        {
            close();
            Changes.Writer.TryComplete();
        }
    }
}
