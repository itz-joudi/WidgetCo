using System.Text.Json;
using Azure.Storage.Queues;
using WidgetCo.Application.Orders.Messages;
using WidgetCo.Application.Ports;
using WidgetCo.Infrastructure.Json;

namespace WidgetCo.Infrastructure.Storage;

/// <summary>
/// CQRS write side: commands become messages on Azure Queue Storage. Sending one small message is fast and
/// cheap, so the API can accept orders at peak-hour rates; the Functions drain the queue at the pace the
/// database can handle (queue-based load leveling). The QueueServiceClient is configured with Base64
/// message encoding, which is what the Functions queue trigger expects by default.
/// </summary>
internal sealed class StorageQueueOrderCommandQueue(QueueServiceClient service) : IOrderCommandQueue
{
    public Task EnqueuePlaceOrderAsync(PlaceOrderMessage message, CancellationToken cancellationToken)
        => SendAsync(OrderQueues.PlaceOrder, message, cancellationToken);

    public Task EnqueueShipOrderAsync(ShipOrderMessage message, CancellationToken cancellationToken)
        => SendAsync(OrderQueues.ShipOrder, message, cancellationToken);

    private Task SendAsync<T>(string queueName, T message, CancellationToken cancellationToken)
        => service.GetQueueClient(queueName).SendMessageAsync(JsonSerializer.Serialize(message, JsonDefaults.Options), cancellationToken);
}
