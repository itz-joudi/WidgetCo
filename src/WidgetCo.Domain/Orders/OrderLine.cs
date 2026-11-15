using WidgetCo.Domain.Common;

namespace WidgetCo.Domain.Orders;

/// <summary>
/// One line of an order. Product name and unit price are a SNAPSHOT taken when the order was placed:
/// later price changes in the catalog must not change what the customer paid.
/// Lines are embedded in the order document (always read together, bounded to 20 per order).
/// </summary>
public sealed record OrderLine
{
    public const int MinQuantity = 1;
    public const int MaxQuantity = 100;

    public OrderLine(Guid productId, string productName, decimal unitPrice, int quantity)
    {
        ProductId = Guard.NotEmpty(productId, nameof(ProductId));
        ProductName = Guard.Required(productName, nameof(ProductName), 200);

        if (unitPrice <= 0)
            throw new DomainException("Unit price must be greater than 0.");
        if (quantity is < MinQuantity or > MaxQuantity)
            throw new DomainException($"Quantity must be between {MinQuantity} and {MaxQuantity}.");

        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public Guid ProductId { get; }
    public string ProductName { get; }
    public decimal UnitPrice { get; }
    public int Quantity { get; }
    public decimal LineTotal => UnitPrice * Quantity;
}
