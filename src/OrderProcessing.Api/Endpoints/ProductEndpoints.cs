using MediatR;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Orders.Queries.GetProducts;

namespace OrderProcessing.Api.Endpoints;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        group.MapGet("/", GetProducts)
            .WithName("GetProducts")
            .WithSummary("List all products with current stock")
            .Produces<IReadOnlyList<ProductResponse>>();

        return app;
    }

    private static async Task<IResult> GetProducts(IMediator mediator, CancellationToken ct)
    {
        var products = await mediator.Send(new GetProductsQuery(), ct);
        return Results.Ok(products);
    }
}
