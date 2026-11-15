using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;

namespace WidgetCo.Infrastructure.Cosmos;

/// <summary>
/// Logs the REQUEST CHARGE (RU) of EVERY Cosmos DB call in one central place, as structured log fields
/// (RequestCharge, Resource, StatusCode). In Application Insights you can then query e.g.
///   traces | where customDimensions.RequestCharge != "" | summarize sum(todouble(customDimensions.RequestCharge)) by tostring(customDimensions.Resource)
/// These numbers feed the RU table and the peak-load calculation in docs/DATA-DESIGN.md.
/// </summary>
internal sealed partial class RequestChargeLoggingHandler(ILogger<RequestChargeLoggingHandler> logger) : RequestHandler
{
    public override async Task<ResponseMessage> SendAsync(RequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);

        var operation = request.Headers["x-ms-documentdb-isquery"] is "True" or "true" ? "QUERY" : request.Method.Method;
        LogRequestCharge(logger, operation, request.RequestUri?.OriginalString ?? "?", (int)response.StatusCode, response.Headers.RequestCharge);

        return response;
    }

    [LoggerMessage(EventId = 4100, Level = LogLevel.Information,
        Message = "Cosmos {Operation} {Resource} -> {StatusCode}, RequestCharge {RequestCharge} RU")]
    private static partial void LogRequestCharge(ILogger logger, string operation, string resource, int statusCode, double requestCharge);
}
