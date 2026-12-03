using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

public interface IOrderWebhookParser
{
    PlatformType Platform { get; }

    bool VerifySignature(
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        string webhookSecret,
        string apiKey);

    Result<ParsedOrderDto> Parse(string rawBody);
}
