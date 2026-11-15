using Azure.Storage.Queues.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace WidgetCo.Functions;

// Placeholder from M0. In M3 this becomes: deserialize PlaceOrderMessage -> mediator.Send(PersistOrderCommand).
public sealed class ProcessPlaceOrder(ILogger<ProcessPlaceOrder> logger)
{
    [Function(nameof(ProcessPlaceOrder))]
    public void Run([QueueTrigger("orders-place", Connection = "AzureWebJobsStorage")] QueueMessage message)
    {
        logger.LogInformation("Received message {MessageId} from orders-place", message.MessageId);
    }
}
