using Azure.Core;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Microsoft.Azure.Cosmos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WidgetCo.Application.Ports;
using WidgetCo.Infrastructure.Configuration;
using WidgetCo.Infrastructure.Cosmos;
using WidgetCo.Infrastructure.Sql;
using WidgetCo.Infrastructure.Storage;

namespace WidgetCo.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the data tier: one ADAPTER per Application PORT. This is the only place that knows which
    /// technology sits behind each interface. All clients are created lazily, so a host only connects to
    /// the stores it actually uses (the Functions app never opens a SQL connection, for example).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SqlOptions>().Configure(o => o.Read(configuration));
        services.AddOptions<CosmosOptions>().Configure(o => o.Read(configuration));
        services.AddOptions<StorageOptions>().Configure(o => o.Read(configuration));

        // ---------- Azure SQL: product catalog ----------
        services.AddDbContext<WidgetCoDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IOptions<SqlOptions>>().Value.ConnectionString
                ?? throw new InvalidOperationException($"Configure {SqlOptions.Section}:ConnectionString (user-secrets locally, app settings in Azure).");

            // Retry transient faults. Azure SQL serverless AUTO-PAUSES when idle (that is what keeps it free);
            // the first connection after a pause can fail while the database resumes.
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 6, TimeSpan.FromSeconds(10), null));
        });
        services.AddMemoryCache();
        services.AddScoped<IProductWriteRepository, SqlProductWriteRepository>();
        services.AddScoped<SqlProductReadRepository>();
        services.AddScoped<IProductReadRepository>(sp =>
            new CachedProductReadRepository(sp.GetRequiredService<SqlProductReadRepository>(), sp.GetRequiredService<IMemoryCache>()));

        // ---------- Cosmos DB: orders, read model, reviews ----------
        services.AddSingleton(sp => CosmosClientFactory.Create(sp.GetRequiredService<IOptions<CosmosOptions>>().Value,
            sp.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<CosmosDb>();
        services.AddSingleton<IOrderWriteRepository, CosmosOrderWriteRepository>();
        services.AddSingleton<IOrderReadRepository, CosmosOrderReadRepository>();
        services.AddSingleton<IOrderProcessingWriteRepository, CosmosOrderProcessingWriteRepository>();
        services.AddSingleton<IOrderProcessingReadRepository, CosmosOrderProcessingReadRepository>();
        services.AddSingleton<IReviewWriteRepository, CosmosReviewWriteRepository>();
        services.AddSingleton<IReviewReadRepository, CosmosReviewReadRepository>();

        // ---------- Storage account: Blob (images), Queue (commands), Table (users) ----------
        services.AddSingleton(sp => Storage(sp,
            cs => new BlobServiceClient(cs),
            (o, cred) => new BlobServiceClient(o.ServiceUri("blob"), cred)));
        services.AddSingleton(sp => Storage(sp,
            cs => new QueueServiceClient(cs, QueueOptions()),
            (o, cred) => new QueueServiceClient(o.ServiceUri("queue"), cred, QueueOptions())));
        services.AddSingleton(sp => Storage(sp,
            cs => new TableServiceClient(cs),
            (o, cred) => new TableServiceClient(o.ServiceUri("table"), cred)));

        services.AddSingleton<BlobProductImageStore>();
        services.AddSingleton<IProductImageStore>(sp => sp.GetRequiredService<BlobProductImageStore>());
        services.AddSingleton<IProductImageUrlSigner>(sp => sp.GetRequiredService<BlobProductImageStore>());
        services.AddSingleton<IOrderCommandQueue, StorageQueueOrderCommandQueue>();
        services.AddSingleton<IUserDirectory, TableUserDirectory>();

        services.AddScoped<StoreInitializer>();
        return services;
    }

    // Must match the Functions queue trigger, which expects Base64-encoded messages by default.
    private static QueueClientOptions QueueOptions() => new() { MessageEncoding = QueueMessageEncoding.Base64 };

    private static T Storage<T>(IServiceProvider sp, Func<string, T> fromConnectionString, Func<StorageOptions, TokenCredential, T> fromIdentity)
    {
        var options = sp.GetRequiredService<IOptions<StorageOptions>>().Value;
        return !string.IsNullOrWhiteSpace(options.ConnectionString)
            ? fromConnectionString(options.ConnectionString)
            : fromIdentity(options, new DefaultAzureCredential());
    }
}
