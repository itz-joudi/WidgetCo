using Microsoft.Extensions.Configuration;

namespace WidgetCo.Infrastructure.Configuration;

// Options pattern. Values come from appsettings.Development.json (emulator values only), user-secrets
// (local passwords) or Azure app settings (production). Never from files in git.
//
// Every store supports two ways to authenticate:
//   - ConnectionString: used locally for the emulators (Azurite, SQL container, Cosmos emulator).
//   - Endpoint / service URI + Managed Identity (DefaultAzureCredential): used in Azure, so no keys at all.

public sealed class SqlOptions
{
    public const string Section = "Sql";
    public string? ConnectionString { get; set; }

    internal void Read(IConfiguration c) => ConnectionString = c[$"{Section}:ConnectionString"];
}

public sealed class CosmosOptions
{
    public const string Section = "Cosmos";

    /// <summary>Local emulator only. In Azure we use <see cref="AccountEndpoint"/> + managed identity.</summary>
    public string? ConnectionString { get; set; }
    public string? AccountEndpoint { get; set; }
    public string DatabaseName { get; set; } = "widgetco";

    /// <summary>Shared database throughput. 1000 RU/s = exactly the free-tier allowance (no cost).</summary>
    public int DatabaseThroughput { get; set; } = 1000;

    /// <summary>ONLY for the local emulator, which uses a self-signed certificate. Never true in Azure.</summary>
    public bool DisableServerCertificateValidation { get; set; }

    internal void Read(IConfiguration c)
    {
        ConnectionString = c[$"{Section}:ConnectionString"];
        AccountEndpoint = c[$"{Section}:AccountEndpoint"];
        DatabaseName = c[$"{Section}:DatabaseName"] ?? DatabaseName;
        if (int.TryParse(c[$"{Section}:DatabaseThroughput"], out var ru)) DatabaseThroughput = ru;
        DisableServerCertificateValidation = bool.TryParse(c[$"{Section}:DisableServerCertificateValidation"], out var d) && d;
    }
}

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Local: "UseDevelopmentStorage=true" (Azurite).</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Azure: e.g. "widgetcost" -> https://widgetcost.blob.core.windows.net etc., with managed identity.</summary>
    public string? AccountName { get; set; }

    internal void Read(IConfiguration c)
    {
        ConnectionString = c[$"{Section}:ConnectionString"];
        AccountName = c[$"{Section}:AccountName"];
    }

    internal Uri ServiceUri(string service) =>
        string.IsNullOrWhiteSpace(AccountName)
            ? throw new InvalidOperationException($"Configure either {Section}:ConnectionString or {Section}:AccountName.")
            : new Uri($"https://{AccountName}.{service}.core.windows.net");
}
