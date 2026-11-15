using FluentValidation;

namespace WidgetCo.Application.Orders.Queries.GetOrderProcessingMetrics;

public sealed class GetOrderProcessingMetricsValidator : AbstractValidator<GetOrderProcessingMetricsQuery>
{
    public GetOrderProcessingMetricsValidator()
    {
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From).WithMessage("'to' must be on or after 'from'.");
        RuleFor(q => q)
            .Must(q => q.To.DayNumber - q.From.DayNumber + 1 <= GetOrderProcessingMetricsQuery.MaxDays)
            .WithName("range")
            .WithMessage($"The date range can be at most {GetOrderProcessingMetricsQuery.MaxDays} days.");
    }
}
