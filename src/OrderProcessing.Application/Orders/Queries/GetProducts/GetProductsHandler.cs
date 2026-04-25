using MediatR;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Interfaces;

namespace OrderProcessing.Application.Orders.Queries.GetProducts;

public class GetProductsHandler : IRequestHandler<GetProductsQuery, IReadOnlyList<ProductResponse>>
{
    private readonly IProductRepository _products;

    public GetProductsHandler(IProductRepository products) => _products = products;

    public async Task<IReadOnlyList<ProductResponse>> Handle(GetProductsQuery query, CancellationToken ct)
    {
        var products = await _products.GetAllAsync(ct);
        return products.Select(p => new ProductResponse(p.Id, p.Name, p.SKU, p.Price, p.StockQuantity)).ToList();
    }
}
