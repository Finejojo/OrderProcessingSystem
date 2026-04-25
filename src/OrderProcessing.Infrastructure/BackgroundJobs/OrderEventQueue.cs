using System.Threading.Channels;
using OrderProcessing.Application.Events;
using OrderProcessing.Application.Interfaces;

namespace OrderProcessing.Infrastructure.BackgroundJobs;

public sealed class OrderEventQueue : IOrderEventQueue
{
    private readonly Channel<OrderPlacedEvent> _channel =
        Channel.CreateUnbounded<OrderPlacedEvent>(new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(OrderPlacedEvent evt) => _channel.Writer.TryWrite(evt);

    public IAsyncEnumerable<OrderPlacedEvent> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}
