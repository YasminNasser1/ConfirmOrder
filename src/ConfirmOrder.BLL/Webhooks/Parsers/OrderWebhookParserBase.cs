using System.Globalization;
using System.Text.Json;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

/// <summary>
/// Abstract base class providing shared JSON extraction and signature verification utilities for platform webhook parsers (OOP Inheritance & DRY).
/// </summary>
public abstract class OrderWebhookParserBase : IOrderWebhookParser
{
    public abstract PlatformType Platform { get; }

    public abstract bool VerifySignature(
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        string webhookSecret,
        string apiKey);

    public abstract Result<ParsedOrderDto> Parse(string rawBody);

    protected static string? GetStringValue(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
            return null;

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            _ => null
        };
    }

    protected static string? GetNestedString(JsonElement element, string parentName, string childName)
    {
        if (element.TryGetProperty(parentName, out var parent) && parent.ValueKind == JsonValueKind.Object)
            return GetStringValue(parent, childName);

        return null;
    }

    protected static decimal? GetDecimalValue(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
            return null;

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var d))
            return d;

        if (prop.ValueKind == JsonValueKind.String
            && decimal.TryParse(prop.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            return parsed;

        return null;
    }
}
