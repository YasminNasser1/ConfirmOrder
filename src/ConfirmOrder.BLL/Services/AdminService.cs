using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Data;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Admin;
using ConfirmOrder.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Services;

public class AdminService : IAdminService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<AdminService> _logger;

    public AdminService(AppDbContext dbContext, ILogger<AdminService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<Result<AdminDashboardDto>> GetDashboardAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        var allTenants = await _dbContext.Tenants
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        var orderCounts = await _dbContext.Orders
            .IgnoreQueryFilters()
            .GroupBy(o => o.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);

        var integrationCounts = await _dbContext.TenantIntegrations
            .IgnoreQueryFilters()
            .GroupBy(i => i.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);

        var summary = new AdminDashboardSummaryDto(
            TotalTenants: allTenants.Count,
            ActiveTenants: allTenants.Count(t => t.IsActive),
            TotalOrders: orderCounts.Values.Sum(),
            TotalMessagesUsed: allTenants.Sum(t => t.UsedMessagesThisMonth),
            TotalQuotaAllocated: allTenants.Sum(t => t.MonthlyMessageQuota));

        IEnumerable<DAL.Entities.Tenant> filtered = allTenants;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = allTenants.Where(t =>
                t.BrandName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.OwnerEmail.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.OwnerPhone.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var items = filtered.Select(t => new AdminTenantItemDto(
            Id: t.Id,
            Name: t.Name,
            BrandName: t.BrandName,
            OwnerEmail: t.OwnerEmail,
            OwnerPhone: t.OwnerPhone,
            CurrentBundle: t.CurrentBundle,
            SubscriptionStatus: t.SubscriptionStatus,
            MonthlyMessageQuota: t.MonthlyMessageQuota,
            UsedMessagesThisMonth: t.UsedMessagesThisMonth,
            RemainingMessages: t.RemainingMessages,
            SubscriptionExpiresAt: t.SubscriptionExpiresAt,
            IsActive: t.IsActive,
            OrdersCount: orderCounts.GetValueOrDefault(t.Id, 0),
            IntegrationsCount: integrationCounts.GetValueOrDefault(t.Id, 0),
            CreatedAt: t.CreatedAt)).ToList();

        return Result<AdminDashboardDto>.Success(new AdminDashboardDto(summary, items, search));
    }

    public async Task<Result> AddQuotaAsync(AddTenantQuotaRequest request, CancellationToken cancellationToken = default)
    {
        if (request.AddedMessages <= 0)
            return Result.Failure("يجب إدخال عدد رسائل أكبر من صفر.");

        var tenant = await _dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);
        if (tenant is null)
            return Result.Failure("التاجر غير موجود.", ErrorCodes.NotFound);

        if (request.BundleTier.HasValue)
        {
            tenant.SubscribeToBundle(request.BundleTier.Value, request.AddedMessages);
        }
        else
        {
            tenant.MonthlyMessageQuota += request.AddedMessages;
            tenant.SubscriptionStatus = SubscriptionStatus.Active;
            if (request.ExtendDays > 0)
            {
                var baseDate = tenant.SubscriptionExpiresAt.HasValue && tenant.SubscriptionExpiresAt.Value > DateTime.UtcNow
                    ? tenant.SubscriptionExpiresAt.Value
                    : DateTime.UtcNow;
                tenant.SubscriptionExpiresAt = baseDate.AddDays(request.ExtendDays);
            }
            tenant.UpdatedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("SuperAdmin added {AddedMessages} messages to tenant {TenantId} ({BrandName}). New quota: {Quota}",
            request.AddedMessages, tenant.Id, tenant.BrandName, tenant.MonthlyMessageQuota);

        return Result.Success();
    }

    public async Task<Result> ResetUsageAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var tenant = await _dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is null)
            return Result.Failure("التاجر غير موجود.", ErrorCodes.NotFound);

        tenant.UsedMessagesThisMonth = 0;
        tenant.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("SuperAdmin reset monthly message usage for tenant {TenantId} ({BrandName})", tenant.Id, tenant.BrandName);
        return Result.Success();
    }

    public async Task<Result> ToggleTenantStatusAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var tenant = await _dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is null)
            return Result.Failure("التاجر غير موجود.", ErrorCodes.NotFound);

        tenant.IsActive = !tenant.IsActive;
        tenant.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("SuperAdmin set tenant {TenantId} ({BrandName}) IsActive={IsActive}", tenant.Id, tenant.BrandName, tenant.IsActive);
        return Result.Success();
    }
}
