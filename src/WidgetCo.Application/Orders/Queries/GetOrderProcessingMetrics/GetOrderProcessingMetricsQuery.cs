using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.ReadModel;

namespace WidgetCo.Application.Orders.Queries.GetOrderProcessingMetrics;

/// <summary>GET /api/metrics/order-processing?from=2026-11-01&amp;to=2026-11-15 (dates are UTC shipped days, inclusive).</summary>
public sealed record GetOrderProcessingMetricsQuery(DateOnly From, DateOnly To) : IQuery<OrderProcessingMetricsDto>
{
    /// <summary>
    /// Each day is one partition, so a range of N days costs N single-partition queries.
    /// Capping the range keeps the cost of one request predictable.
    /// </summary>
    public const int MaxDays = 31;
}

/// <summary>The "order processed" metric from the scenario: shippedDate - orderDate, per day and overall.</summary>
public sealed record OrderProcessingMetricsDto(
    DateOnly From,
    DateOnly To,
    int TotalOrders,
    double? AverageMinutes,
    double? MinMinutes,
    double? MaxMinutes,
    IReadOnlyList<DailyProcessingStats> Days);
