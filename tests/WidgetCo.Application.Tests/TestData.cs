using WidgetCo.Application.Common.Models;
using WidgetCo.Domain.Orders;
using WidgetCo.Domain.Products;
using WidgetCo.Domain.Users;

namespace WidgetCo.Application.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 15, 13, 0, 0, TimeSpan.Zero);

    public static AddressDto AddressDto(string city = "Haarlem") => new("Bijdorplaan 15", city, "2015CE", "NL");

    public static UserProfile NewUser(Guid? id = null, string city = "Haarlem")
        => UserProfile.Create(id ?? Guid.NewGuid(), "Jan Jansen", "jan@example.com", AddressDto(city).ToDomain(), Now);

    public static Product NewProduct(decimal price = 19.95m, bool active = true, string name = "Widget Pro")
    {
        var product = Product.Create(Guid.NewGuid(), 1, name, "desc", null, price);
        if (!active)
            product.Update(product.Name, product.Description, product.Specifications, product.Price, isActive: false);
        return product;
    }

    public static Order NewOrder(Guid? customerId = null)
        => Order.Place(Guid.CreateVersion7(), customerId ?? Guid.NewGuid(), AddressDto().ToDomain(),
            [new OrderLine(Guid.NewGuid(), "Widget", 10m, 1)], Now);
}

/// <summary>Deterministic clock for tests.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
