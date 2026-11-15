using MediatR;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using WidgetCo.Application.Orders.Commands.ProjectOrderProcessing;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Infrastructure.Configuration;
using WidgetCo.Infrastructure.Cosmos;

namespace WidgetCo.Functions.Functions;

/// <summary>
/// Function 3 (CQRS read side): listens to the Cosmos DB CHANGE FEED of 'orders' and keeps the
/// 'order-processing' read model up to date, so the metrics query never has to scan or compute over orders.
///
/// - The change feed is an ordered log of every insert/update, per partition. The trigger stores its position
///   (a "lease" per partition range) in the 'leases' container, so with several Function instances each one
///   processes different partitions, and after a restart it continues where it stopped.
/// - CreateLeaseContainerIfNotExists = false: the container is created by Bicep / the local initializer.
///   With managed identity (Cosmos data-plane RBAC) the app is not even allowed to create containers.
/// - StartFromBeginning = true: on the very first run, existing orders are projected too.
/// - The change feed is polled every 5 s (default). Polling more often gives fresher metrics but costs
///   RUs on every poll, even when nothing changed.
/// </summary>
public sealed class ProjectOrderProcessing(IMediator mediator, ILogger<ProjectOrderProcessing> logger)
{
    [Function(nameof(ProjectOrderProcessing))]
    public async Task Run(
        [CosmosDBTrigger(
            databaseName: CosmosOptions.DefaultDatabaseName,
            containerName: CosmosContainers.Orders,
            Connection = FunctionSettings.CosmosConnection,
            LeaseContainerName = CosmosContainers.Leases,
            CreateLeaseContainerIfNotExists = false,
            StartFromBeginning = true,
            MaxItemsPerInvocation = 100)]
        IReadOnlyList<OrderChange> changes,
        CancellationToken cancellationToken)
    {
        var projected = await mediator.Send(new ProjectOrderProcessingCommand(changes), cancellationToken);

        logger.LogInformation("Change feed: {ChangeCount} order change(s) received, {ProjectedCount} shipped order(s) projected",
            changes.Count, projected);
    }
}
