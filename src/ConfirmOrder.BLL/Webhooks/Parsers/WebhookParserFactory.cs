using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Webhooks.Parsers;

public interface IWebhookParserFactory
{
    IOrderWebhookParser? GetParser(PlatformType platform);
}

public class WebhookParserFactory : IWebhookParserFactory
{
    private readonly IReadOnlyDictionary<PlatformType, IOrderWebhookParser> _parsers;

    public WebhookParserFactory(IEnumerable<IOrderWebhookParser> parsers)
    {
        _parsers = parsers.ToDictionary(p => p.Platform);
    }

    public IOrderWebhookParser? GetParser(PlatformType platform)
        => _parsers.GetValueOrDefault(platform);
}
