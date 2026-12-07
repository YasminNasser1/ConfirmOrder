using System.Security.Cryptography;
using System.Text;
using ConfirmOrder.BLL;
using ConfirmOrder.BLL.Features.VoiceFallback;
using ConfirmOrder.BLL.Helpers;
using ConfirmOrder.BLL.Templates;
using ConfirmOrder.BLL.Webhooks.Parsers;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ConfirmOrder.Tests;

public class OrderFlowTests
{
    [Theory]
    [InlineData("01012345678", "+201012345678")]
    [InlineData("201012345678", "+201012345678")]
    [InlineData("+20 101-234-5678", "+201012345678")]
    public void PhoneNormalizer_ShouldNormalizeEgyptianNumbers(string input, string expected)
    {
        var result = PhoneNormalizer.Normalize(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void CustomOrderParser_ShouldVerifyApiKeyAndParsePayload()
    {
        var parser = new CustomOrderParser();
        const string json = """
            {
              "externalOrderId": "ORD-1001",
              "orderNumber": "3734",
              "customerName": "Basil",
              "customerPhone": "01012345678",
              "totalAmount": 879.00,
              "currency": "ج.م",
              "items": [
                { "productName": "Knitted Blouse", "variant": "Baby Pink - S/m", "quantity": 1, "unitPrice": 879.00 }
              ]
            }
            """;

        var headers = new Dictionary<string, string> { ["X-Api-Key"] = "co_live_testkey" };

        Assert.True(parser.VerifySignature(json, headers, "whsec_test", "co_live_testkey"));

        var parsed = parser.Parse(json);
        Assert.True(parsed.IsSuccess);
        Assert.Equal("3734", parsed.Value!.OrderNumber);
        Assert.Equal("Basil", parsed.Value.CustomerName);
        Assert.Single(parsed.Value.Items);
    }

    [Fact]
    public void ShopifyOrderParser_ShouldVerifyHmacAndParsePayload()
    {
        var parser = new ShopifyOrderParser();
        const string secret = "shopify_secret_123";
        const string json = """
            {
              "id": 99887766,
              "name": "#3734",
              "total_price": "879.00",
              "currency": "EGP",
              "customer": { "first_name": "Basil", "last_name": "Ahmed", "phone": "+201012345678" },
              "line_items": [
                { "title": "Knitted Blouse", "variant_title": "Baby Pink - S/m", "quantity": 1, "price": "879.00" }
              ]
            }
            """;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(json)));
        var headers = new Dictionary<string, string> { ["X-Shopify-Hmac-Sha256"] = sig };

        Assert.True(parser.VerifySignature(json, headers, secret, "co_live_x"));

        var parsed = parser.Parse(json);
        Assert.True(parsed.IsSuccess);
        Assert.Equal("99887766", parsed.Value!.ExternalOrderId);
        Assert.Equal("3734", parsed.Value.OrderNumber);
        Assert.Equal("Basil Ahmed", parsed.Value.CustomerName);
    }

    [Fact]
    public void EasyOrderParser_ShouldVerifySecretAndParsePayload()
    {
        var parser = new EasyOrderParser();
        const string secret = "easy_secret_123";
        const string json = """
            {
              "id": "eo-555",
              "short_id": "3734",
              "full_name": "Basil",
              "phone": "01012345678",
              "total_cost": 879.00,
              "cart_items": [
                { "product_name": "Knitted Blouse", "variant_name": "Baby Pink - S/m", "quantity": 1, "price": 879.00 }
              ]
            }
            """;

        var headers = new Dictionary<string, string> { ["secret"] = secret };
        Assert.True(parser.VerifySignature(json, headers, secret, "co_live_x"));

        var parsed = parser.Parse(json);
        Assert.True(parsed.IsSuccess);
        Assert.Equal("eo-555", parsed.Value!.ExternalOrderId);
        Assert.Equal(879.00m, parsed.Value.TotalAmount);
    }

    [Fact]
    public void OrderMessageBuilder_ShouldContainBrandItemsAndThreeButtons()
    {
        var order = new Order
        {
            OrderNumber = "3734",
            CustomerName = "Basil",
            TotalAmount = 879.00m,
            Currency = "ج.م",
            Items =
            [
                new OrderItem { ProductName = "Knitted Blouse", Variant = "Baby Pink - S/m", Quantity = 1, UnitPrice = 879.00m }
            ]
        };

        var payload = OrderMessageBuilder.BuildConfirmationMessage(order, "Lura");

        Assert.Contains("أهلاً أ/ Basil", payload.BodyText);
        Assert.Contains("حضرتك طلبت من براند Lura", payload.BodyText);
        Assert.Contains("Knitted Blouse - Baby Pink - S/m", payload.BodyText);
        Assert.Contains("879.00 ج.م", payload.BodyText);
        Assert.Equal(3, payload.Buttons.Count);
        Assert.Equal(WhatsAppButtonIds.ConfirmOrder, payload.Buttons[0].Id);
        Assert.Equal(WhatsAppButtonIds.CancelOrder, payload.Buttons[1].Id);
        Assert.Equal(WhatsAppButtonIds.RequestSupport, payload.Buttons[2].Id);
    }

    [Fact]
    public void Order_DomainMethods_ShouldTransitionStatusAndReturnHistory()
    {
        var order = new Order
        {
            TenantId = Guid.NewGuid(),
            OrderNumber = "5001",
            Status = OrderStatus.ConfirmationSent
        };

        var confirmHistory = order.Confirm();
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.NotNull(order.ConfirmedAt);
        Assert.Equal(OrderStatus.ConfirmationSent, confirmHistory.FromStatus);
        Assert.Equal(OrderStatus.Confirmed, confirmHistory.ToStatus);

        var cancelHistory = order.Cancel("المقاس غير مناسب");
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal("المقاس غير مناسب", order.CancellationReason);
        Assert.NotNull(order.CancelledAt);
        Assert.Equal(OrderStatus.Cancelled, cancelHistory.ToStatus);
    }

    [Fact]
    public void Tenant_BundleFeatureGating_ShouldIsolateFeaturesPerBundleTier()
    {
        var tenant = Tenant.CreateTrial("Lura Store", "Lura", "owner@lura.com", "01012345678");

        // Starter bundle: neither Prepaid Upsell nor AI Voice Fallback should be allowed
        Assert.Equal(BundleTier.StarterConfirmation, tenant.CurrentBundle);
        Assert.False(tenant.CanUsePrepaidUpsellFeature());
        Assert.False(tenant.ShouldSendPrepaidUpsell());
        Assert.False(tenant.CanUseAiVoiceFallbackFeature());
        Assert.False(tenant.ShouldTriggerAiVoiceFallback());

        // Growth bundle: Prepaid Upsell allowed & enabled, AI Voice Fallback still locked
        tenant.SubscribeToBundle(BundleTier.GrowthPrepaid, 2000);
        Assert.True(tenant.CanUsePrepaidUpsellFeature());
        Assert.True(tenant.ShouldSendPrepaidUpsell());
        Assert.False(tenant.CanUseAiVoiceFallbackFeature());
        Assert.False(tenant.ShouldTriggerAiVoiceFallback());

        // Pro bundle: both Prepaid Upsell and AI Voice Fallback allowed & enabled
        tenant.SubscribeToBundle(BundleTier.ProAiVoice, 5000);
        Assert.True(tenant.CanUsePrepaidUpsellFeature());
        Assert.True(tenant.ShouldSendPrepaidUpsell());
        Assert.True(tenant.CanUseAiVoiceFallbackFeature());
        Assert.True(tenant.ShouldTriggerAiVoiceFallback());
    }

    [Fact]
    public void Order_PrepaidOfferAndVoiceFallback_ShouldCalculateDiscountAndTransitionStatus()
    {
        var order = new Order
        {
            TenantId = Guid.NewGuid(),
            OrderNumber = "7001",
            TotalAmount = 1000m,
            Currency = "ج.م",
            Status = OrderStatus.ConfirmationSent
        };

        // Voice Call Fallback confirmation
        var voiceHistory = order.ApplyVoiceCallOutcome(VoiceFallbackReason.MessageUnreadOrIgnored, isConfirmed: true);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(VoiceCallStatus.ConfirmedByVoice, order.VoiceCallStatus);
        Assert.Equal(VoiceFallbackReason.MessageUnreadOrIgnored, order.VoiceFallbackReason);
        Assert.Equal("AI_Voice_Call", voiceHistory.ChangedBy);

        // Attach 5% Prepaid Offer
        var discounted = order.AttachPrepaidOffer(5m, "https://localhost:7120/Checkout/Pay/123");
        Assert.Equal(950m, discounted);
        Assert.Equal(950m, order.DiscountedTotalAmount);
        Assert.Equal(OrderPaymentStatus.PrepaidOfferSent, order.PaymentStatus);

        // Complete online payment via Apple Pay
        var paymentHistory = order.MarkAsPaidOnline(PaymentMethodType.ApplePay, "APAY-20261129-111222");
        Assert.Equal(OrderPaymentStatus.PaidOnline, order.PaymentStatus);
        Assert.Equal(PaymentMethodType.ApplePay, order.PaidWithMethod);
        Assert.NotNull(order.PaidAt);
        Assert.Contains("Apple Pay", paymentHistory.Note);
    }

    [Fact]
    public void FeatureFlags_DefaultRelease1Config_ShouldDisableRelease2FeaturesAndVoiceWorker()
    {
        var defaults = new FeatureFlagsOptions();
        Assert.False(defaults.EnableBundles);
        Assert.False(defaults.EnablePrepaidCheckout);
        Assert.False(defaults.EnableVoiceFallback);
        Assert.False(defaults.EnableSimulationTools);

        // When EnableVoiceFallback = false, background worker must NOT be registered
        var disabledConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FeatureFlags:EnableVoiceFallback"] = "false"
            })
            .Build();

        var disabledServices = new ServiceCollection();
        disabledServices.AddBusinessLogicLayer(disabledConfig);
        Assert.DoesNotContain(disabledServices, d =>
            d.ServiceType == typeof(IHostedService) &&
            d.ImplementationType == typeof(UnreadOrdersVoiceFallbackWorker));

        // When EnableVoiceFallback = true, background worker IS registered
        var enabledConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FeatureFlags:EnableVoiceFallback"] = "true"
            })
            .Build();

        var enabledServices = new ServiceCollection();
        enabledServices.AddBusinessLogicLayer(enabledConfig);
        Assert.Contains(enabledServices, d =>
            d.ServiceType == typeof(IHostedService) &&
            d.ImplementationType == typeof(UnreadOrdersVoiceFallbackWorker));
    }
}
