using OrderProcessing.Application.Events;

namespace OrderProcessing.Application.Interfaces;

public interface IOrderEventQueue
{
    void Enqueue(OrderPlacedEvent evt);
    IAsyncEnumerable<OrderPlacedEvent> ReadAllAsync(CancellationToken ct);
}
