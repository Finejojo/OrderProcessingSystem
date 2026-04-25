namespace OrderProcessing.Application.DTOs;

public record ProductResponse(Guid Id, string Name, string SKU, decimal Price, int StockQuantity);
