using MediatR;
using OrderProcessing.Domain.Entities;

namespace OrderProcessing.Application.Events;

public record OrderPlacedEvent(Order Order) : INotification;
