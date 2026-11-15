using System.Text.Json;
using System.Text.Json.Serialization;

namespace WidgetCo.Infrastructure.Json;

/// <summary>
/// One JSON format for everything we persist or put on a queue: camelCase (so Cosmos documents get the
/// mandatory lower-case "id"), enums as strings (readable documents and messages).
/// </summary>
public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
