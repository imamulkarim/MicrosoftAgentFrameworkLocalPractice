using System.ComponentModel;

namespace HostYourAgent;

public class AITools
{
    // ============================================================================
    // C# Tool Definitions (decorated with [Description] for schema generation)
    // ============================================================================
    [Description("Look up the shipping status and estimated delivery date for an order ID.")]
    public static string LookupOrderStatus(
        [Description("The order identifier, such as ORD-1042.")] string orderId)
    {
        // Replace with your real database or service call
        return orderId.ToUpperInvariant() switch
        {
            "ORD-1042" => "Order ORD-1042 is currently out for delivery and will arrive today by 6:00 PM.",
            "ORD-2099" => "Order ORD-2099 is being packed at the warehouse and ships tomorrow.",
            _ => $"No order found matching ID '{orderId}'."
        };
    }

    [Description("Get the current weather conditions for a city.")]
    public static string GetWeather(
        [Description("The city name, such as Dhaka or Amsterdam.")] string city)
    {
        return $"The current weather in {city} is 26°C with clear skies.";
    }
}
