using System.Text.Json;
using WidgetCo.Infrastructure.Json;

namespace WidgetCo.Functions;

/// <summary>Names of the app settings that hold the trigger connections (values live in local.settings.json / Azure app settings).</summary>
internal static class FunctionSettings
{
    /// <summary>
    /// Storage account with the order queues. Locally "UseDevelopmentStorage=true" (Azurite); in Azure the
    /// identity-based form "AzureWebJobsStorage__accountName" (managed identity, no keys).
    /// </summary>
    public const string QueueConnection = "AzureWebJobsStorage";

    /// <summary>Cosmos account for the change-feed trigger. In Azure: "CosmosDb__accountEndpoint" + managed identity.</summary>
    public const string CosmosConnection = "CosmosDb";
}

internal static class QueueMessage
{
    /// <summary>
    /// Deserializes a queue message with the same JSON settings the API used to write it.
    /// A message that cannot be read throws, is retried and ends up in the "-poison" queue for inspection.
    /// </summary>
    public static T Read<T>(string json) where T : class
        => JsonSerializer.Deserialize<T>(json, JsonDefaults.Options)
           ?? throw new InvalidOperationException($"Queue message could not be read as {typeof(T).Name}.");
}
