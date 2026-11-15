using Shouldly;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Domain.Tests.Orders;

public class OrderLineTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public void Quantity_outside_1_to_100_is_rejected(int quantity)
    {
        Should.Throw<DomainException>(() => new OrderLine(Guid.NewGuid(), "Widget", 10m, quantity));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void Quantity_on_the_boundaries_is_allowed(int quantity)
    {
        new OrderLine(Guid.NewGuid(), "Widget", 10m, quantity).Quantity.ShouldBe(quantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Unit_price_must_be_positive(decimal price)
    {
        Should.Throw<DomainException>(() => new OrderLine(Guid.NewGuid(), "Widget", price, 1));
    }

    [Fact]
    public void Line_total_is_unit_price_times_quantity()
    {
        new OrderLine(Guid.NewGuid(), "Widget", 19.95m, 3).LineTotal.ShouldBe(59.85m);
    }
}
