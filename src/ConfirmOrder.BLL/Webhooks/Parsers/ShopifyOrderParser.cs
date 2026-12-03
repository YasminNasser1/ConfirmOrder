using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

public class ShopifyOrderParser : OrderWebhookParserBase
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public override PlatformType Platform => PlatformType.Shopify;

    public override bool VerifySignature(string rawBody, IReadOnlyDictionary<string, string> headers, string webhookSecret, string apiKey)
    {
        var hmacHeader = WebhookSecurityHelper.GetHeader(headers, "X-Shopify-Hmac-Sha256");
        if (!string.IsNullOrWhiteSpace(hmacHeader))
            return WebhookSecurityHelper.VerifyHmacSha256Base64(rawBody, webhookSecret, hmacHeader);

        var headerApiKey = WebhookSecurityHelper.GetHeader(headers, "X-Api-Key");
        return !string.IsNullOrWhiteSpace(headerApiKey) && WebhookSecurityHelper.FixedTimeEquals(apiKey, headerApiKey.Trim());
    }

    public override Result<ParsedOrderDto> Parse(string rawBody)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<ShopifyOrderPayload>(rawBody, JsonOptions);
            if (payload is null || payload.Id == 0)
                return Result<ParsedOrderDto>.Failure("Invalid Shopify order payload.", ErrorCodes.InvalidPayload);

            var phone = payload.Phone
                ?? payload.Customer?.Phone
                ?? payload.ShippingAddress?.Phone;

            if (string.IsNullOrWhiteSpace(phone))
                return Result<ParsedOrderDto>.Failure("Customer phone number is missing in Shopify order.", ErrorCodes.MissingPhone);

            var customerName = $"{payload.Customer?.FirstName} {payload.Customer?.LastName}".Trim();
            if (string.IsNullOrWhiteSpace(customerName))
                customerName = payload.ShippingAddress?.Name ?? DomainDefaults.DefaultCustomerName;

            _ = decimal.TryParse(payload.TotalPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var total);

            var items = payload.LineItems?.Select(i =>
            {
                _ = decimal.TryParse(i.Price, NumberStyles.Any, CultureInfo.InvariantCulture, out var unitPrice);
                return new ParsedOrderItemDto(
                    ProductName: i.Title ?? DomainDefaults.DefaultProductName,
                    Variant: i.VariantTitle,
                    Quantity: i.Quantity > 0 ? i.Quantity : 1,
                    UnitPrice: unitPrice);
            }).ToList() ?? [];

            var orderNumber = !string.IsNullOrWhiteSpace(payload.Name)
                ? payload.Name.TrimStart('#')
                : payload.OrderNumber.ToString(CultureInfo.InvariantCulture);

            return Result<ParsedOrderDto>.Success(new ParsedOrderDto(
                ExternalOrderId: payload.Id.ToString(CultureInfo.InvariantCulture),
                OrderNumber: orderNumber,
                CustomerName: customerName,
                CustomerPhone: phone,
                TotalAmount: total,
                Currency: string.IsNullOrWhiteSpace(payload.Currency) ? "EGP" : payload.Currency,
                Items: items,
                CustomerNotes: payload.Note));
        }
        catch (JsonException ex)
        {
            return Result<ParsedOrderDto>.Failure($"Invalid Shopify JSON payload: {ex.Message}", ErrorCodes.InvalidJson);
        }
    }

    private sealed class ShopifyOrderPayload
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        [JsonPropertyName("order_number")] public long OrderNumber { get; set; }
        [JsonPropertyName("total_price")] public string? TotalPrice { get; set; }
        public string? Currency { get; set; }
        public string? Phone { get; set; }
        public string? Note { get; set; }
        public ShopifyCustomer? Customer { get; set; }
        [JsonPropertyName("shipping_address")] public ShopifyAddress? ShippingAddress { get; set; }
        [JsonPropertyName("line_items")] public List<ShopifyLineItem>? LineItems { get; set; }
    }

    private sealed class ShopifyCustomer
    {
        [JsonPropertyName("first_name")] public string? FirstName { get; set; }
        [JsonPropertyName("last_name")] public string? LastName { get; set; }
        public string? Phone { get; set; }
    }

    private sealed class ShopifyAddress
    {
        public string? Name { get; set; }
        public string? Phone { get; set; }
    }

    private sealed class ShopifyLineItem
    {
        public string? Title { get; set; }
        [JsonPropertyName("variant_title")] public string? VariantTitle { get; set; }
        public int Quantity { get; set; }
        public string? Price { get; set; }
    }
}
