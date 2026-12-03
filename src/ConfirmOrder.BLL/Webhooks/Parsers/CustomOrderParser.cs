using System.Text.Json;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

public class CustomOrderParser : OrderWebhookParserBase
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public override PlatformType Platform => PlatformType.Custom;

    public override bool VerifySignature(string rawBody, IReadOnlyDictionary<string, string> headers, string webhookSecret, string apiKey)
    {
        var headerApiKey = WebhookSecurityHelper.GetHeader(headers, "X-Api-Key");
        if (!string.IsNullOrWhiteSpace(headerApiKey) && WebhookSecurityHelper.FixedTimeEquals(apiKey, headerApiKey.Trim()))
            return true;

        var signature = WebhookSecurityHelper.GetHeader(headers, "X-Signature");
        return !string.IsNullOrWhiteSpace(signature)
            && WebhookSecurityHelper.VerifyHmacSha256Hex(rawBody, webhookSecret, signature);
    }

    public override Result<ParsedOrderDto> Parse(string rawBody)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<CustomOrderPayload>(rawBody, JsonOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.ExternalOrderId) || string.IsNullOrWhiteSpace(payload.CustomerPhone))
                return Result<ParsedOrderDto>.Failure("Missing required fields (externalOrderId, customerPhone).", ErrorCodes.InvalidPayload);

            var items = payload.Items?.Select(i => new ParsedOrderItemDto(
                ProductName: i.ProductName,
                Variant: i.Variant,
                Quantity: i.Quantity > 0 ? i.Quantity : 1,
                UnitPrice: i.UnitPrice)).ToList() ?? [];

            return Result<ParsedOrderDto>.Success(new ParsedOrderDto(
                ExternalOrderId: payload.ExternalOrderId,
                OrderNumber: string.IsNullOrWhiteSpace(payload.OrderNumber) ? payload.ExternalOrderId : payload.OrderNumber,
                CustomerName: string.IsNullOrWhiteSpace(payload.CustomerName) ? DomainDefaults.DefaultCustomerName : payload.CustomerName,
                CustomerPhone: payload.CustomerPhone,
                TotalAmount: payload.TotalAmount,
                Currency: string.IsNullOrWhiteSpace(payload.Currency) ? DomainDefaults.DefaultCurrency : payload.Currency,
                Items: items,
                CustomerNotes: payload.Notes));
        }
        catch (JsonException ex)
        {
            return Result<ParsedOrderDto>.Failure($"Invalid Custom JSON payload: {ex.Message}", ErrorCodes.InvalidJson);
        }
    }

    private sealed record CustomOrderPayload(
        string ExternalOrderId,
        string? OrderNumber,
        string? CustomerName,
        string CustomerPhone,
        decimal TotalAmount,
        string? Currency,
        List<CustomOrderItem>? Items,
        string? Notes);

    private sealed record CustomOrderItem(
        string ProductName,
        string? Variant,
        int Quantity,
        decimal UnitPrice);
}
