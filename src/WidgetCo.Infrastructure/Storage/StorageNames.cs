using WidgetCo.Application.Orders.Messages;

namespace WidgetCo.Infrastructure.Storage;

public static class StorageNames
{
    /// <summary>Private container; clients only get time-limited read links (SAS).</summary>
    public const string ProductImagesContainer = "product-images";

    /// <summary>The user directory shared with the other Wiley and Co department (own table = own access boundary).</summary>
    public const string UsersTable = "Users";

    public static readonly string[] Queues = [OrderQueues.PlaceOrder, OrderQueues.ShipOrder];
}
