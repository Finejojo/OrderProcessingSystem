using MediatR;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Orders.Commands.PlaceOrder;
using OrderProcessing.Application.Orders.Queries.GetOrder;

namespace OrderProcessing.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders");

        group.MapPost("/", PlaceOrder)
            .WithName("PlaceOrder")
            .WithSummary("Place a new order")
            .Produces<OrderResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}", GetOrder)
            .WithName("GetOrder")
            .WithSummary("Get an order by ID")
            .Produces<OrderResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> PlaceOrder(
        PlaceOrderRequest request,
        IMediator mediator,
        CancellationToken ct)
    {
        var command = new PlaceOrderCommand(request.CustomerEmail, request.Items, request.IdempotencyKey);
        var result = await mediator.Send(command, ct);
        return Results.CreatedAtRoute("GetOrder", new { id = result.Id }, result);
    }

    private static async Task<IResult> GetOrder(Guid id, IMediator mediator, CancellationToken ct)
    {
        var result = await mediator.Send(new GetOrderQuery(id), ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
}
