using Shouldly;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Orders;
using static WidgetCo.Domain.Tests.TestData;

namespace WidgetCo.Domain.Tests.Orders;

public class OrderTests
{
    [Fact]
    public void Place_creates_order_with_status_placed_and_no_shipped_date()
    {
        var order = NewOrder();

        order.Status.ShouldBe(OrderStatus.Placed);
        order.ShippedDate.ShouldBeNull();
        order.ProcessingTime.ShouldBeNull();
        order.OrderDate.ShouldBe(Now);
    }

    [Fact]
    public void Total_is_computed_from_the_lines()
    {
        var order = NewOrder(Line(price: 10m, quantity: 3), Line(price: 2.50m, quantity: 2));

        order.Total.ShouldBe(35m);
    }

    [Fact]
    public void Place_without_lines_is_rejected()
    {
        Should.Throw<DomainException>(() => Order.Place(Guid.NewGuid(), Guid.NewGuid(), Address(), [], Now))
            .Message.ShouldContain("at least one line");
    }

    [Fact]
    public void Place_with_more_than_20_lines_is_rejected()
    {
        var lines = Enumerable.Range(0, Order.MaxLines + 1).Select(_ => Line()).ToArray();

        Should.Throw<DomainException>(() => NewOrder(lines)).Message.ShouldContain("at most 20");
    }

    [Fact]
    public void Place_with_exactly_20_lines_is_allowed()
    {
        var lines = Enumerable.Range(0, Order.MaxLines).Select(_ => Line()).ToArray();

        NewOrder(lines).Lines.Count.ShouldBe(Order.MaxLines);
    }

    [Fact]
    public void Place_with_the_same_product_twice_is_rejected()
    {
        var productId = Guid.NewGuid();

        Should.Throw<DomainException>(() => NewOrder(Line(productId: productId), Line(productId: productId)));
    }

    [Fact]
    public void Place_with_empty_customer_id_is_rejected()
    {
        Should.Throw<DomainException>(() => Order.Place(Guid.NewGuid(), Guid.Empty, Address(), [Line()], Now));
    }

    [Fact]
    public void MarkShipped_sets_shipped_date_status_and_processing_time()
    {
        var order = NewOrder();
        var shippedAt = Now.AddHours(19).AddMinutes(30);

        var changed = order.MarkShipped(shippedAt);

        changed.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Shipped);
        order.ShippedDate.ShouldBe(shippedAt);
        order.ProcessingTime.ShouldBe(TimeSpan.FromMinutes(19 * 60 + 30));
    }

    [Fact]
    public void MarkShipped_before_the_order_date_is_rejected()
    {
        var order = NewOrder();

        Should.Throw<DomainException>(() => order.MarkShipped(Now.AddMinutes(-1)));
        order.Status.ShouldBe(OrderStatus.Placed);
    }

    [Fact]
    public void MarkShipped_replay_with_the_same_timestamp_is_ignored()
    {
        var order = NewOrder();
        var shippedAt = Now.AddDays(1);
        order.MarkShipped(shippedAt);

        var changed = order.MarkShipped(shippedAt);

        changed.ShouldBeFalse();
        order.ShippedDate.ShouldBe(shippedAt);
    }

    [Fact]
    public void MarkShipped_a_second_time_with_another_timestamp_is_rejected()
    {
        var order = NewOrder();
        order.MarkShipped(Now.AddDays(1));

        Should.Throw<DomainException>(() => order.MarkShipped(Now.AddDays(2))).Message.ShouldContain("already shipped");
    }

    [Fact]
    public void Rehydrate_restores_a_shipped_order()
    {
        var shippedAt = Now.AddHours(5);

        var order = Order.Rehydrate(Guid.NewGuid(), Guid.NewGuid(), Address(), [Line()], Now, OrderStatus.Shipped, shippedAt);

        order.Status.ShouldBe(OrderStatus.Shipped);
        order.ProcessingTime.ShouldBe(TimeSpan.FromHours(5));
    }

    [Fact]
    public void Rehydrate_shipped_order_without_shipped_date_is_rejected()
    {
        Should.Throw<DomainException>(() =>
            Order.Rehydrate(Guid.NewGuid(), Guid.NewGuid(), Address(), [Line()], Now, OrderStatus.Shipped, null));
    }
}
