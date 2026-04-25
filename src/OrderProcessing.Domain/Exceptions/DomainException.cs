namespace OrderProcessing.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

public class InsufficientStockException : DomainException
{
    public InsufficientStockException(string sku, int available, int requested)
        : base($"Insufficient stock for '{sku}'. Available: {available}, Requested: {requested}") { }
}

public class ProductNotFoundException : DomainException
{
    public ProductNotFoundException(Guid productId)
        : base($"Product '{productId}' not found.") { }
}
