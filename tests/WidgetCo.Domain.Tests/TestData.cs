using WidgetCo.Domain.Common;
using WidgetCo.Domain.Orders;

namespace WidgetCo.Domain.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 15, 13, 0, 0, TimeSpan.Zero);

    public static Address Address() => new("Bijdorplaan 15", "Haarlem", "2015CE", "NL");

    public static OrderLine Line(decimal price = 19.95m, int quantity = 2, Guid? productId = null)
        => new(productId ?? Guid.NewGuid(), "Widget Pro", price, quantity);

    public static Order NewOrder(params OrderLine[] lines)
        => Domain.Orders.Order.Place(Guid.CreateVersion7(), Guid.NewGuid(), Address(),
            lines.Length == 0 ? [Line()] : lines, Now);
}
