using FluentValidation;
using Shouldly;
using WidgetCo.Application.Common.Behaviors;
using WidgetCo.Application.Orders.Queries.GetOrderProcessingMetrics;
using WidgetCo.Application.Orders.ReadModel;

namespace WidgetCo.Application.Tests.Common;

public class ValidationBehaviorTests
{
    private static readonly OrderProcessingMetricsDto Response = new(default, default, 0, null, null, null, Array.Empty<DailyProcessingStats>());

    [Fact]
    public async Task Invalid_request_throws_and_never_reaches_the_handler()
    {
        var behavior = new ValidationBehavior<GetOrderProcessingMetricsQuery, OrderProcessingMetricsDto>(
            [new GetOrderProcessingMetricsValidator()]);
        var handlerCalled = false;

        var invalid = new GetOrderProcessingMetricsQuery(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 1));

        await Should.ThrowAsync<ValidationException>(() => behavior.Handle(invalid, _ =>
        {
            handlerCalled = true;
            return Task.FromResult(Response);
        }, CancellationToken.None));

        handlerCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task Valid_request_is_passed_to_the_handler()
    {
        var behavior = new ValidationBehavior<GetOrderProcessingMetricsQuery, OrderProcessingMetricsDto>(
            [new GetOrderProcessingMetricsValidator()]);

        var valid = new GetOrderProcessingMetricsQuery(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 10));

        var result = await behavior.Handle(valid, _ => Task.FromResult(Response), CancellationToken.None);

        result.ShouldBeSameAs(Response);
    }

    [Fact]
    public async Task Request_without_validators_is_passed_through()
    {
        var behavior = new ValidationBehavior<GetOrderProcessingMetricsQuery, OrderProcessingMetricsDto>([]);

        var result = await behavior.Handle(new GetOrderProcessingMetricsQuery(default, default),
            _ => Task.FromResult(Response), CancellationToken.None);

        result.ShouldBeSameAs(Response);
    }
}
