using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Queues;
using Microsoft.Azure.Cosmos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WidgetCo.Infrastructure.Configuration;
using WidgetCo.Infrastructure.Cosmos;
using WidgetCo.Infrastructure.Sql;
using WidgetCo.Infrastructure.Storage;

namespace WidgetCo.Infrastructure;

/// <summary>
/// LOCAL DEVELOPMENT ONLY: creates every database, container, queue and table in the emulators and applies
/// the SQL migration (including seed data). In Azure, infra/main.bicep creates the resources instead, so the
/// running app never needs permission to create infrastructure (least privilege).
/// </summary>
public sealed partial class StoreInitializer(
    WidgetCoDbContext db,
    CosmosClient cosmos,
    IOptions<CosmosOptions> cosmosOptions,
    BlobServiceClient blobs,
    QueueServiceClient queues,
    TableServiceClient tables,
    ILogger<StoreInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await db.Database.MigrateAsync(cancellationToken);
        Log(logger, "SQL migrations applied");

        var database = (await cosmos.CreateDatabaseIfNotExistsAsync(cosmosOptions.Value.DatabaseName,
            ThroughputProperties.CreateManualThroughput(cosmosOptions.Value.DatabaseThroughput), cancellationToken: cancellationToken)).Database;
        foreach (var container in CosmosContainers.Definitions())
            await database.CreateContainerIfNotExistsAsync(container, cancellationToken: cancellationToken);
        Log(logger, "Cosmos database and containers ready");

        await blobs.GetBlobContainerClient(StorageNames.ProductImagesContainer).CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        foreach (var queue in StorageNames.Queues)
            await queues.GetQueueClient(queue).CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        await tables.CreateTableIfNotExistsAsync(StorageNames.UsersTable, cancellationToken);
        Log(logger, "Blob container, queues and table ready");
    }

    [LoggerMessage(EventId = 4000, Level = LogLevel.Information, Message = "Store initialization: {Step}")]
    private static partial void Log(ILogger logger, string step);
}
