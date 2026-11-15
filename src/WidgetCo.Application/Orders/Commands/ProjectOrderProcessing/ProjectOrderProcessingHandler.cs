using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Orders.Commands.ProjectOrderProcessing;

/// <summary>
/// Builds the CQRS read model. The change feed contains every insert/update of the 'orders' container;
/// only orders that are shipped have a processing time, all other changes are skipped.
/// Upsert with id = orderId makes this safe to replay (the change feed is also at-least-once).
/// Upserts run one after another on purpose: a change-feed batch can hold up to 100 items, and writing
/// them all at once would spike RU consumption on the shared database throughput.
/// </summary>
public sealed class ProjectOrderProcessingHandler(IOrderProcessingWriteRepository readModel)
    : ICommandHandler<ProjectOrderProcessingCommand, int>
{
    public async Task<int> Handle(ProjectOrderProcessingCommand command, CancellationToken cancellationToken)
    {
        var projected = 0;
        foreach (var change in command.Changes.Where(OrderProcessingEntry.IsShipped))
        {
            var entry = OrderProcessingEntry.Create(change.Id, change.OrderDate, change.ShippedDate!.Value);
            await readModel.UpsertAsync(entry, cancellationToken);
            projected++;
        }

        return projected;
    }
}
