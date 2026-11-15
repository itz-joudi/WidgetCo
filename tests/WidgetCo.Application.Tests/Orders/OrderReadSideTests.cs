using FluentValidation.TestHelper;
using NSubstitute;
using Shouldly;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Orders.Commands.ProjectOrderProcessing;
using WidgetCo.Application.Orders.Dtos;
using WidgetCo.Application.Orders.Queries.GetOrder;
using WidgetCo.Application.Orders.Queries.GetOrderProcessingMetrics;
using WidgetCo.Application.Orders.ReadModel;
using WidgetCo.Application.Ports;
using static WidgetCo.Application.Tests.TestData;

namespace WidgetCo.Application.Tests.Orders;

public class ProjectOrderProcessingHandlerTests
{
    private readonly IOrderProcessingWriteRepository _readModel = Substitute.For<IOrderProcessingWriteRepository>();

    [Fact]
    public async Task Only_shipped_orders_are_projected()
    {
        var placed = new OrderChange(Guid.NewGuid(), Guid.NewGuid(), "Placed", Now, null);
        var shipped = new OrderChange(Guid.NewGuid(), Guid.NewGuid(), "Shipped", Now, Now.AddMinutes(90));

        var count = await new ProjectOrderProcessingHandler(_readModel)
            .Handle(new ProjectOrderProcessingCommand([placed, shipped]), CancellationToken.None);

        count.ShouldBe(1);
        await _readModel.Received(1).UpsertAsync(Arg.Is<OrderProcessingEntry>(e => e.OrderId == shipped.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Processing_minutes_are_precomputed_and_the_partition_is_the_UTC_shipped_day()
    {
        // Shipped at 00:30 Dutch time on 17 Nov = 23:30 UTC on 16 Nov: the partition must be the UTC day.
        var orderDate = new DateTimeOffset(2026, 11, 16, 9, 0, 0, TimeSpan.Zero);
        var shippedDate = new DateTimeOffset(2026, 11, 17, 0, 30, 0, TimeSpan.FromHours(1));
        OrderProcessingEntry? written = null;
        await _readModel.UpsertAsync(Arg.Do<OrderProcessingEntry>(e => written = e), Arg.Any<CancellationToken>());

        await new ProjectOrderProcessingHandler(_readModel).Handle(
            new ProjectOrderProcessingCommand([new OrderChange(Guid.NewGuid(), Guid.NewGuid(), "Shipped", orderDate, shippedDate)]),
            CancellationToken.None);

        written.ShouldNotBeNull();
        written.ShippedDay.ShouldBe(new DateOnly(2026, 11, 16));
        written.ProcessingMinutes.ShouldBe(14.5 * 60);
    }
}

public class GetOrderProcessingMetricsTests
{
    private readonly IOrderProcessingReadRepository _readModel = Substitute.For<IOrderProcessingReadRepository>();
    private static readonly DateOnly Day1 = new(2026, 11, 1);

    [Fact]
    public async Task Overall_average_is_weighted_by_the_number_of_orders_per_day()
    {
        _readModel.GetDailyStatsAsync(Day1, Arg.Any<CancellationToken>()).Returns(new DailyProcessingStats(Day1, 1, 100, 100, 100));
        _readModel.GetDailyStatsAsync(Day1.AddDays(1), Arg.Any<CancellationToken>()).Returns(new DailyProcessingStats(Day1.AddDays(1), 3, 20, 10, 30));

        var result = await new GetOrderProcessingMetricsHandler(_readModel)
            .Handle(new GetOrderProcessingMetricsQuery(Day1, Day1.AddDays(1)), CancellationToken.None);

        result.TotalOrders.ShouldBe(4);
        result.AverageMinutes.ShouldBe(40); // (1*100 + 3*20) / 4, NOT (100 + 20) / 2 = 60
        result.MinMinutes.ShouldBe(10);
        result.MaxMinutes.ShouldBe(100);
        result.Days.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Every_day_in_the_range_is_one_partition_query()
    {
        _readModel.GetDailyStatsAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(ci => new DailyProcessingStats(ci.Arg<DateOnly>(), 0, null, null, null));

        var result = await new GetOrderProcessingMetricsHandler(_readModel)
            .Handle(new GetOrderProcessingMetricsQuery(Day1, Day1.AddDays(6)), CancellationToken.None);

        await _readModel.ReceivedWithAnyArgs(7).GetDailyStatsAsync(default, default);
        result.TotalOrders.ShouldBe(0);
        result.AverageMinutes.ShouldBeNull();
    }

    [Fact]
    public void Range_longer_than_31_days_is_rejected()
        => new GetOrderProcessingMetricsValidator().TestValidate(new GetOrderProcessingMetricsQuery(Day1, Day1.AddDays(31)))
            .ShouldHaveValidationErrorFor("range");

    [Fact]
    public void From_after_to_is_rejected()
        => new GetOrderProcessingMetricsValidator().TestValidate(new GetOrderProcessingMetricsQuery(Day1.AddDays(1), Day1))
            .ShouldHaveValidationErrorFor(q => q.To);
}

public class GetOrderHandlerTests
{
    [Fact]
    public async Task Returns_the_order_from_the_read_repository()
    {
        var orders = Substitute.For<IOrderReadRepository>();
        var dto = OrderDto.FromDomain(NewOrder());
        orders.GetAsync(dto.CustomerId, dto.Id, Arg.Any<CancellationToken>()).Returns(dto);

        var result = await new GetOrderHandler(orders).Handle(new GetOrderQuery(dto.CustomerId, dto.Id), CancellationToken.None);

        result.ShouldBe(dto);
    }

    [Fact]
    public async Task Unknown_order_gives_not_found()
    {
        var orders = Substitute.For<IOrderReadRepository>();

        await Should.ThrowAsync<NotFoundException>(() =>
            new GetOrderHandler(orders).Handle(new GetOrderQuery(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None));
    }
}
