using Azure.Monitor.OpenTelemetry.AspNetCore;
using Scalar.AspNetCore;
using WidgetCo.Api.Errors;
using WidgetCo.Application;
using WidgetCo.Infrastructure;

// Composition root of the Web API (presentation tier). It wires the business tier (AddApplication) to the
// data tier (AddInfrastructure). Controllers only talk to IMediator.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Azure only: send requests, dependencies and logs (incl. the Cosmos RU log lines) to Application Insights.
if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
    builder.Services.AddOpenTelemetry().UseAzureMonitor();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Features:ApiDocs"))
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar  (interactive API docs for the demo)
}

if (app.Environment.IsDevelopment())
{
    // Local only: create databases, containers, queues and tables in the emulators (Bicep does this in Azure).
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<StoreInitializer>().InitializeAsync(app.Lifetime.ApplicationStopping);
}

app.UseHttpsRedirection();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

/// <summary>Makes the entry point visible to WebApplicationFactory in WidgetCo.Api.Tests.</summary>
public partial class Program;
