using OrderProcessing.Domain.Exceptions;

namespace OrderProcessing.Domain.Entities;

public class Product
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = default!;
    public string SKU { get; private set; } = default!;
    public decimal Price { get; private set; }
    public int StockQuantity { get; private set; }

    public byte[] RowVersion { get; private set; } = default!;

    private Product() { }

    public static Product Create(string name, string sku, decimal price, int stockQuantity)
        => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            SKU = sku,
            Price = price,
            StockQuantity = stockQuantity,
            RowVersion = []
        };

    public bool HasSufficientStock(int quantity) => StockQuantity >= quantity;

    public void DeductStock(int quantity)
    {
        if (!HasSufficientStock(quantity))
            throw new InsufficientStockException(SKU, StockQuantity, quantity);

        StockQuantity -= quantity;
    }
}
