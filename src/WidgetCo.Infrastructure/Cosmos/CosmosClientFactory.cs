using Azure.Identity;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WidgetCo.Infrastructure.Configuration;
using WidgetCo.Infrastructure.Json;

namespace WidgetCo.Infrastructure.Cosmos;

internal static class CosmosClientFactory
{
    /// <summary>
    /// One CosmosClient per process (registered as singleton). The client holds connection pools and
    /// partition routing caches; creating one per request is a well-known performance anti-pattern.
    /// </summary>
    public static CosmosClient Create(CosmosOptions options, ILoggerFactory loggerFactory)
    {
        var clientOptions = new CosmosClientOptions
        {
            ApplicationName = "WidgetCo",
            UseSystemTextJsonSerializerWithOptions = JsonDefaults.Options,
            CustomHandlers = { new RequestChargeLoggingHandler(loggerFactory.CreateLogger<RequestChargeLoggingHandler>()) },
        };

        if (options.DisableServerCertificateValidation)
        {
            // Local emulator only: self-signed certificate, gateway mode, single endpoint.
            // In Azure the default DIRECT mode is used (TCP straight to the replicas: lower latency).
            clientOptions.ConnectionMode = ConnectionMode.Gateway;
            clientOptions.LimitToEndpoint = true;
            clientOptions.HttpClientFactory = () => new HttpClient(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
            });
        }

        if (!string.IsNullOrWhiteSpace(options.ConnectionString))
            return new CosmosClient(options.ConnectionString, clientOptions);

        if (string.IsNullOrWhiteSpace(options.AccountEndpoint))
            throw new InvalidOperationException($"Configure {CosmosOptions.Section}:ConnectionString or {CosmosOptions.Section}:AccountEndpoint.");

        // Azure: Microsoft Entra ID + managed identity, no account keys in configuration.
        return new CosmosClient(options.AccountEndpoint, new DefaultAzureCredential(), clientOptions);
    }
}

/// <summary>Gives repositories their containers without every repository knowing database names.</summary>
public sealed class CosmosDb(CosmosClient client, IOptions<CosmosOptions> options)
{
    public CosmosClient Client => client;
    public Database Database => client.GetDatabase(options.Value.DatabaseName);
    public Container Orders => Database.GetContainer(CosmosContainers.Orders);
    public Container OrderProcessing => Database.GetContainer(CosmosContainers.OrderProcessing);
    public Container Reviews => Database.GetContainer(CosmosContainers.Reviews);
}
