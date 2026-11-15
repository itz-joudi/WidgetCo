using Azure.Core.Serialization;
using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WidgetCo.Application;
using WidgetCo.Infrastructure;
using WidgetCo.Infrastructure.Json;

// Composition root of the Functions app (isolated worker, .NET 10). Same business tier and data tier as the
// API; the two hosts never call each other, they only share the queue message contracts (loose coupling).
var builder = FunctionsApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Trigger payloads (e.g. change-feed documents) are deserialized with the same JSON settings we write with.
builder.Services.Configure<WorkerOptions>(o => o.Serializer = new JsonObjectSerializer(JsonDefaults.Options));

// Send telemetry to Application Insights only when a connection string is configured (i.e. in Azure).
if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry()
        .UseFunctionsWorkerDefaults()
        .UseAzureMonitorExporter();
}

builder.Build().Run();
