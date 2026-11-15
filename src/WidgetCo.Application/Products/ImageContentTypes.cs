namespace WidgetCo.Application.Products;

/// <summary>
/// Allowed upload types. The file extension of the blob is derived from the validated content type,
/// never from the client's file name.
/// </summary>
public static class ImageContentTypes
{
    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
    };

    public static IReadOnlyCollection<string> Allowed => Extensions.Keys;

    public static bool IsAllowed(string? contentType) => contentType is not null && Extensions.ContainsKey(contentType);

    public static string ExtensionFor(string contentType) => Extensions[contentType];
}
