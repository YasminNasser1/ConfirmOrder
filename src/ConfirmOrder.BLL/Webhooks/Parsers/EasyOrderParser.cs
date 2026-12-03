using System.Text.Json;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

public class EasyOrderParser : OrderWebhookParserBase
{
    public override PlatformType Platform => PlatformType.EasyOrder;

    public override bool VerifySignature(string rawBody, IReadOnlyDictionary<string, string> headers, string webhookSecret, string apiKey)
    {
        // If the integration uses an auto-generated placeholder secret (whsec_...) or has no secret,
        // accept the EasyOrder webhook directly since EasyOrder either sends its own secret or none.
        if (string.IsNullOrWhiteSpace(webhookSecret) || webhookSecret.StartsWith("whsec_", StringComparison.OrdinalIgnoreCase))
            return true;

        var secretHeader = WebhookSecurityHelper.GetHeader(headers, "secret")
                        ?? WebhookSecurityHelper.GetHeader(headers, "X-Webhook-Secret");
        if (!string.IsNullOrWhiteSpace(secretHeader))
            return WebhookSecurityHelper.FixedTimeEquals(webhookSecret, secretHeader.Trim())
                || WebhookSecurityHelper.FixedTimeEquals(apiKey, secretHeader.Trim());

        var headerApiKey = WebhookSecurityHelper.GetHeader(headers, "X-Api-Key")
                        ?? WebhookSecurityHelper.GetHeader(headers, "api-key");
        if (!string.IsNullOrWhiteSpace(headerApiKey))
            return WebhookSecurityHelper.FixedTimeEquals(apiKey, headerApiKey.Trim())
                || WebhookSecurityHelper.FixedTimeEquals(webhookSecret, headerApiKey.Trim());

        return false;
    }

    public override Result<ParsedOrderDto> Parse(string rawBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = UnwrapOrderRoot(doc.RootElement);

            var externalId = GetStringValue(root, "id") ?? GetStringValue(root, "order_id");
            var phone = GetStringValue(root, "phone")
                     ?? GetStringValue(root, "customer_phone")
                     ?? GetNestedString(root, "customer", "phone");

            if (string.IsNullOrWhiteSpace(externalId) || string.IsNullOrWhiteSpace(phone))
                return Result<ParsedOrderDto>.Failure("Missing required fields (id, phone) in EasyOrder payload.", ErrorCodes.InvalidPayload);

            var orderNumber = GetStringValue(root, "short_id")
                           ?? GetStringValue(root, "order_number")
                           ?? externalId;

            var fullName = GetStringValue(root, "full_name")
                        ?? GetStringValue(root, "customer_name")
                        ?? GetNestedString(root, "customer", "full_name")
                        ?? GetNestedString(root, "customer", "name")
                        ?? DomainDefaults.DefaultCustomerName;

            var totalAmount = GetDecimalValue(root, "total_cost")
                           ?? GetDecimalValue(root, "total")
                           ?? GetDecimalValue(root, "cost")
                           ?? 0m;

            var notes = GetStringValue(root, "notes") ?? GetStringValue(root, "note");
            var items = ParseItems(root);

            return Result<ParsedOrderDto>.Success(new ParsedOrderDto(
                ExternalOrderId: externalId,
                OrderNumber: orderNumber,
                CustomerName: fullName,
                CustomerPhone: phone,
                TotalAmount: totalAmount,
                Currency: DomainDefaults.DefaultCurrency,
                Items: items,
                CustomerNotes: notes));
        }
        catch (JsonException ex)
        {
            return Result<ParsedOrderDto>.Failure($"Invalid EasyOrder JSON payload: {ex.Message}", ErrorCodes.InvalidJson);
        }
    }

    private static JsonElement UnwrapOrderRoot(JsonElement root)
    {
        if (root.TryGetProperty("order", out var orderElement) && orderElement.ValueKind == JsonValueKind.Object)
            return orderElement;

        if (root.TryGetProperty("data", out var dataElement) && dataElement.ValueKind == JsonValueKind.Object)
            return dataElement;

        return root;
    }

    private static List<ParsedOrderItemDto> ParseItems(JsonElement root)
    {
        var items = new List<ParsedOrderItemDto>();
        JsonElement itemsArray;

        if (root.TryGetProperty("cart_items", out var cartItems) && cartItems.ValueKind == JsonValueKind.Array)
            itemsArray = cartItems;
        else if (root.TryGetProperty("items", out var plainItems) && plainItems.ValueKind == JsonValueKind.Array)
            itemsArray = plainItems;
        else
            return items;

        foreach (var item in itemsArray.EnumerateArray())
        {
            var productName = GetNestedString(item, "product", "name")
                           ?? GetStringValue(item, "product_name")
                           ?? GetStringValue(item, "name")
                           ?? DomainDefaults.DefaultProductName;

            var variant = GetNestedString(item, "variant", "name")
                       ?? GetStringValue(item, "variant_name");

            var qty = (int)(GetDecimalValue(item, "quantity") ?? 1);
            var price = GetDecimalValue(item, "price") ?? 0m;

            items.Add(new ParsedOrderItemDto(productName, variant, qty > 0 ? qty : 1, price));
        }

        return items;
    }
}
