using ConfirmOrder.BLL.Consumers;
using ConfirmOrder.BLL.Features.Bundles;
using ConfirmOrder.BLL.Features.PrepaidCheckout;
using ConfirmOrder.BLL.Features.PrepaidCheckout.Gateways;
using ConfirmOrder.BLL.Features.VoiceFallback;
using ConfirmOrder.BLL.Features.VoiceFallback.Providers;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.BLL.Services;
using ConfirmOrder.BLL.Services.Security;
using ConfirmOrder.BLL.Services.StoreSync;
using ConfirmOrder.BLL.Webhooks.Parsers;
using ConfirmOrder.BLL.WhatsApp;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Options;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConfirmOrder.BLL;

public static class DependencyInjection
{
    public static IServiceCollection AddBusinessLogicLayer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAutoMapper(typeof(DependencyInjection).Assembly);

        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.Configure<FeatureFlagsOptions>(configuration.GetSection(FeatureFlagsOptions.SectionName));

        var featureFlags = configuration.GetSection(FeatureFlagsOptions.SectionName).Get<FeatureFlagsOptions>() ?? new FeatureFlagsOptions();

        // Security & Auth (SRP)
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        // Core Application Services
        services.AddScoped<ITenantProvider, TenantProvider>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IIntegrationService, IntegrationService>();
        services.AddScoped<IOrderIngestionService, OrderIngestionService>();
        services.AddScoped<IOrderQueryService, OrderQueryService>();
        services.AddScoped<IWhatsAppInboundService, WhatsAppInboundService>();

        // Feature 1: Bundles & Feature Gating
        services.AddScoped<IBundleService, BundleService>();

        // Feature 2: Prepaid 5% Discount Upsell & Checkout ("4. تقبض فلوسك قبل الشحن")
        services.AddScoped<IPaymentGatewayStrategy, HostedPaymentGatewayStrategy>();
        services.AddScoped<IPrepaidOfferService, PrepaidOfferService>();

        // Feature 3: AI Voice Call Fallback ("مفيش طلب يضيع - #ivr-fallback")
        services.AddScoped<IAiVoiceCallProvider, SmartAiVoiceCallProvider>();
        services.AddScoped<IVoiceFallbackService, VoiceFallbackService>();
        if (featureFlags.EnableVoiceFallback)
        {
            services.AddHostedService<UnreadOrdersVoiceFallbackWorker>();
        }

        // Store Sync Strategies (OCP)
        services.AddHttpClient<EasyOrderStoreSyncStrategy>();
        services.AddHttpClient<WebhookCallbackStoreSyncStrategy>();
        services.AddScoped<IPlatformStoreSyncStrategy>(sp => sp.GetRequiredService<EasyOrderStoreSyncStrategy>());
        services.AddScoped<IPlatformStoreSyncStrategy>(sp => sp.GetRequiredService<WebhookCallbackStoreSyncStrategy>());
        services.AddScoped<IStoreSyncService, StoreSyncService>();

        // WhatsApp Providers & Gateway Client
        services.AddHttpClient();
        services.AddHttpClient<IWhatsAppGatewayClient, WhatsAppGatewayClient>();
        services.AddHttpClient<MetaWhatsAppProvider>();
        services.AddHttpClient<BaileysWhatsAppProvider>();
        services.AddScoped<MockWhatsAppProvider>();
        services.AddScoped<IWhatsAppProvider, SmartWhatsAppProvider>();

        // Webhook Parsers (OCP & Inheritance)
        services.AddSingleton<IOrderWebhookParser, CustomOrderParser>();
        services.AddSingleton<IOrderWebhookParser, ShopifyOrderParser>();
        services.AddSingleton<IOrderWebhookParser, EasyOrderParser>();
        services.AddSingleton<IWebhookParserFactory, WebhookParserFactory>();

        var rabbitOptions = configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
        services.AddMassTransit(x =>
        {
            x.AddConsumer<SendOrderConfirmationConsumer>();

            if (rabbitOptions.Enabled)
            {
                x.UsingRabbitMq((context, cfg) =>
                {
                    cfg.Host(rabbitOptions.Host, rabbitOptions.VirtualHost, h =>
                    {
                        h.Username(rabbitOptions.Username);
                        h.Password(rabbitOptions.Password);
                    });

                    cfg.UseMessageRetry(r => r.Exponential(3, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(2)));
                    cfg.ConfigureEndpoints(context);
                });
            }
            else
            {
                x.UsingInMemory((context, cfg) =>
                {
                    cfg.UseMessageRetry(r => r.Exponential(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1)));
                    cfg.ConfigureEndpoints(context);
                });
            }
        });

        return services;
    }
}
