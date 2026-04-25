using OrderProcessing.Domain.Enums;

namespace OrderProcessing.Domain.Entities;

public class Order
{
    public Guid Id { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string CustomerEmail { get; private set; } = default!;
    public OrderStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private readonly List<OrderItem> _items = [];
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    private Order() { }

    public static Order Create(string customerEmail, string? idempotencyKey = null)
        => new()
        {
            Id = Guid.NewGuid(),
            CustomerEmail = customerEmail,
            IdempotencyKey = idempotencyKey,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

    public void AddItem(Product product, int quantity)
    {
        _items.Add(OrderItem.Create(Id, product.Id, product.Name, quantity, product.Price));
        TotalAmount += product.Price * quantity;
    }

    public void Confirm() => Status = OrderStatus.Confirmed;
    public void Fail(string reason) => Status = OrderStatus.Failed;
}
