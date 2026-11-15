namespace WidgetCo.Infrastructure.Sql;

/// <summary>
/// Demo catalog: 3 categories, 20 products (one of them inactive, to demo "inactive products cannot be
/// ordered"). Fixed ids so requests.http can refer to them. Applied by the EF Core migration.
/// </summary>
internal static class SeedData
{
    public static readonly Guid WidgetPro = Guid.Parse("31a6b8a4-0f91-4d0e-b51d-596f2ba1c9ac");
    public static readonly Guid WidgetClassicDiscontinued = Guid.Parse("dac16e2a-3668-4ff3-a19a-22df211ba5d1");

    public static readonly object[] Categories =
    [
        new { Id = 1, Name = "Widgets" },
        new { Id = 2, Name = "Gadgets" },
        new { Id = 3, Name = "Accessories" },
    ];

    public static readonly object[] Products =
    [
        P("31a6b8a4-0f91-4d0e-b51d-596f2ba1c9ac", 1, "Widget Pro", 19.95m, ("Weight", "250 g"), ("Colour", "Graphite")),
        P("ffca1a31-1c2b-4c2b-ada4-a870c5fffa77", 1, "Widget Mini", 9.95m, ("Weight", "90 g"), ("Colour", "White")),
        P("74a1f5d5-1284-45df-9f35-c0f2ea04d923", 1, "Widget Max", 39.50m, ("Weight", "600 g"), ("Colour", "Black")),
        P("d0d3442d-e560-42d6-b36c-fd706d1a2e57", 1, "Widget Eco", 14.95m, ("Material", "Recycled plastic")),
        P("b41c2a18-8812-4247-b040-55bab53e5553", 1, "Widget Duo", 27.00m, ("Pieces", "2")),
        P("9dcb5e85-1a5d-499c-9f4f-7d398101d47d", 1, "Widget Turbo", 49.99m, ("Speed", "3000 rpm")),
        P("8796756f-abd3-4c91-bdb5-ab73f98f88b5", 1, "Widget Kids", 7.49m, ("Age", "6+")),
        P("facfcf2e-00df-46a2-b950-c68b42af352d", 2, "Gadget One", 59.00m, ("Battery", "2000 mAh")),
        P("c4324d06-52a0-4ad6-b643-a006bab3efb4", 2, "Gadget Air", 79.00m, ("Battery", "3000 mAh"), ("Weight", "120 g")),
        P("00882d8e-3c45-42bf-be1b-1ab1ee6702c0", 2, "Gadget Home", 129.00m, ("Power", "230 V")),
        P("52b90b75-5f84-4a14-a313-a9a3c2bbc474", 2, "Gadget Travel", 45.00m, ("Size", "10 x 6 cm")),
        P("38e56cdc-ef6b-4b95-b288-4fbf53bd7b10", 2, "Gadget Smart", 99.95m, ("Connectivity", "Bluetooth 5.3")),
        P("f42129e9-e423-472f-81fc-2eb3ecc86c6e", 2, "Gadget Lite", 24.95m, ("Battery", "800 mAh")),
        P("981cf381-1abe-42a6-9feb-07e313069f09", 3, "Widget Case", 12.95m, ("Fits", "Widget Pro, Widget Max")),
        P("cb57b786-e7f3-40ef-b9b7-34476d96777d", 3, "Charging Cable", 8.95m, ("Length", "1 m"), ("Connector", "USB-C")),
        P("a5d148e2-8044-47f4-b75f-8c7ff119fae6", 3, "Wall Mount", 15.00m, ("Screws", "Included")),
        P("904b4979-eb20-4b0f-90f9-3440f9a949eb", 3, "Cleaning Kit", 6.50m),
        P("1432695a-98bb-4179-8138-ccddfdc1fbf9", 3, "Spare Battery", 18.00m, ("Capacity", "2000 mAh")),
        P("f1a37d18-d5b0-4bdd-aaa1-af23cf962dbc", 3, "Gift Wrap", 2.95m),
        P("dac16e2a-3668-4ff3-a19a-22df211ba5d1", 1, "Widget Classic (discontinued)", 11.95m, isActive: false),
    ];

    private static object P(string id, int categoryId, string name, decimal price, params (string Key, string Value)[] specs)
        => P(id, categoryId, name, price, isActive: true, specs);

    private static object P(string id, int categoryId, string name, decimal price, bool isActive, params (string Key, string Value)[] specs) => new
    {
        Id = Guid.Parse(id),
        CategoryId = categoryId,
        Name = name,
        Description = $"{name}: part of the WidgetCo demo catalog.",
        Specifications = (IReadOnlyDictionary<string, string>)specs.ToDictionary(s => s.Key, s => s.Value),
        Price = price,
        IsActive = isActive,
    };
}
