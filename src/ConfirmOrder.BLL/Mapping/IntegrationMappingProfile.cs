using AutoMapper;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.DTOs.Integrations;

namespace ConfirmOrder.BLL.Mapping;

public class IntegrationMappingProfile : Profile
{
    public IntegrationMappingProfile()
    {
        CreateMap<TenantIntegration, IntegrationResponse>()
            .ForCtorParam(nameof(IntegrationResponse.WebhookUrl), opt => opt.MapFrom((src, ctx) =>
            {
                var baseUrl = ctx.Items.TryGetValue("BaseWebhookUrl", out var value)
                    ? value?.ToString() ?? string.Empty
                    : string.Empty;
                var platformSlug = src.PlatformType.ToString().ToLowerInvariant();
                return $"{baseUrl.TrimEnd('/')}/api/webhooks/{src.TenantId}/{platformSlug}";
            }))
            .ForCtorParam(nameof(IntegrationResponse.HasStoreApiAccessToken),
                opt => opt.MapFrom(src => !string.IsNullOrWhiteSpace(src.StoreApiAccessToken)))
            .ForCtorParam(nameof(IntegrationResponse.HasWhatsAppAccessToken),
                opt => opt.MapFrom(src => !string.IsNullOrWhiteSpace(src.WhatsAppAccessToken)));
    }
}
