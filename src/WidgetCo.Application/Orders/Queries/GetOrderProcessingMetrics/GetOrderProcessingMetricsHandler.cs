using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Orders.Queries.GetOrderProcessingMetrics;

/// <summary>
/// Fans out one single-partition aggregate query per day (in parallel, they are independent partitions)
/// and combines the results. The overall average is WEIGHTED by the number of orders per day: simply
/// averaging the daily averages would give a quiet day the same weight as a peak day.
/// </summary>
public sealed class GetOrderProcessingMetricsHandler(IOrderProcessingReadRepository readModel)
    : IQueryHandler<GetOrderProcessingMetricsQuery, OrderProcessingMetricsDto>
{
    public async Task<OrderProcessingMetricsDto> Handle(GetOrderProcessingMetricsQuery query, CancellationToken cancellationToken)
    {
        var dayCount = query.To.DayNumber - query.From.DayNumber + 1;
        var days = Enumerable.Range(0, dayCount).Select(query.From.AddDays);

        var stats = await Task.WhenAll(days.Select(d => readModel.GetDailyStatsAsync(d, cancellationToken)));
        var withOrders = stats.Where(s => s.OrderCount > 0 && s.AverageMinutes is not null).ToList();

        var total = withOrders.Sum(s => s.OrderCount);
        double? average = total == 0
            ? null
            : Math.Round(withOrders.Sum(s => s.AverageMinutes!.Value * s.OrderCount) / total, 2);

        return new OrderProcessingMetricsDto(
            query.From,
            query.To,
            total,
            average,
            withOrders.Count == 0 ? null : withOrders.Min(s => s.MinMinutes),
            withOrders.Count == 0 ? null : withOrders.Max(s => s.MaxMinutes),
            stats.OrderBy(s => s.Day).ToList());
    }
}
