using System.ComponentModel.DataAnnotations;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.DTOs.Admin;

public record AdminDashboardSummaryDto(
    int TotalTenants,
    int ActiveTenants,
    int TotalOrders,
    int TotalMessagesUsed,
    int TotalQuotaAllocated);

public record AdminTenantItemDto(
    Guid Id,
    string Name,
    string BrandName,
    string OwnerEmail,
    string OwnerPhone,
    BundleTier CurrentBundle,
    SubscriptionStatus SubscriptionStatus,
    int MonthlyMessageQuota,
    int UsedMessagesThisMonth,
    int RemainingMessages,
    DateTime? SubscriptionExpiresAt,
    bool IsActive,
    int OrdersCount,
    int IntegrationsCount,
    DateTime CreatedAt);

public record AdminDashboardDto(
    AdminDashboardSummaryDto Summary,
    IReadOnlyList<AdminTenantItemDto> Tenants,
    string? SearchQuery);

public record AddTenantQuotaRequest(
    [Required] Guid TenantId,
    [Range(1, 1000000)] int AddedMessages,
    BundleTier? BundleTier = null,
    int ExtendDays = 30);
