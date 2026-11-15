using WidgetCo.Domain.Common;

namespace WidgetCo.Domain.Orders;

/// <summary>
/// Order aggregate. Holds the two dates from the scenario (orderDate, shippedDate) that together
/// give the "order processed" metric, and enforces the order business rules.
/// </summary>
public sealed class Order
{
    public const int MaxLines = 20;

    private Order(Guid id, Guid customerId, Address shippingAddress, IReadOnlyList<OrderLine> lines, DateTimeOffset orderDate)
    {
        Id = id;
        CustomerId = customerId;
        ShippingAddress = shippingAddress;
        Lines = lines;
        OrderDate = orderDate;
        Status = OrderStatus.Placed;
    }

    public Guid Id { get; }

    /// <summary>Only the id of the customer: user data lives in a separate store (shared with another department).</summary>
    public Guid CustomerId { get; }

    public Address ShippingAddress { get; }
    public IReadOnlyList<OrderLine> Lines { get; }
    public DateTimeOffset OrderDate { get; }
    public DateTimeOffset? ShippedDate { get; private set; }
    public OrderStatus Status { get; private set; }

    /// <summary>Always computed from the lines, never accepted from a client.</summary>
    public decimal Total => Lines.Sum(l => l.LineTotal);

    /// <summary>The "order processed" metric for this order; null until the order is shipped.</summary>
    public TimeSpan? ProcessingTime => ShippedDate - OrderDate;

    /// <summary>Creates a new order and enforces all creation rules.</summary>
    public static Order Place(Guid id, Guid customerId, Address shippingAddress, IEnumerable<OrderLine> lines, DateTimeOffset orderDate)
    {
        ArgumentNullException.ThrowIfNull(shippingAddress);
        ArgumentNullException.ThrowIfNull(lines);

        var lineList = lines.ToList();
        if (lineList.Count == 0)
            throw new DomainException("An order must have at least one line.");
        if (lineList.Count > MaxLines)
            throw new DomainException($"An order can have at most {MaxLines} lines.");
        if (lineList.Select(l => l.ProductId).Distinct().Count() != lineList.Count)
            throw new DomainException("Each product may appear only once per order; increase the quantity instead.");

        var order = new Order(
            Guard.NotEmpty(id, nameof(Id)),
            Guard.NotEmpty(customerId, nameof(CustomerId)),
            shippingAddress,
            lineList.AsReadOnly(),
            orderDate);

        if (order.Total < 0)
            throw new DomainException("The order total cannot be negative.");

        return order;
    }

    /// <summary>Rebuilds an existing order from storage (used by repositories only).</summary>
    public static Order Rehydrate(
        Guid id, Guid customerId, Address shippingAddress, IEnumerable<OrderLine> lines,
        DateTimeOffset orderDate, OrderStatus status, DateTimeOffset? shippedDate)
    {
        var order = Place(id, customerId, shippingAddress, lines, orderDate);
        if (status == OrderStatus.Shipped)
        {
            if (shippedDate is null)
                throw new DomainException("A shipped order must have a shipped date.");
            order.MarkShipped(shippedDate.Value);
        }

        return order;
    }

    /// <summary>
    /// Marks the order as shipped.
    /// Returns <c>true</c> when the state changed and <c>false</c> when this is a REPLAY of the same
    /// shipment (same timestamp). Queues deliver at-least-once, so the same message can arrive twice;
    /// a replay must be harmless (idempotency). Shipping a second time with a different timestamp is a
    /// real business error and throws.
    /// </summary>
    public bool MarkShipped(DateTimeOffset shippedAt)
    {
        if (Status == OrderStatus.Shipped)
        {
            if (ShippedDate == shippedAt)
                return false;

            throw new DomainException($"Order {Id} was already shipped at {ShippedDate:O}.");
        }

        if (shippedAt < OrderDate)
            throw new DomainException("An order cannot be shipped before it was placed.");

        ShippedDate = shippedAt;
        Status = OrderStatus.Shipped;
        return true;
    }
}
