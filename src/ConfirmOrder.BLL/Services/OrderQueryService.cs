using System.Linq.Expressions;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Features.VoiceFallback;
using Microsoft.EntityFrameworkCore;

namespace ConfirmOrder.BLL.Services;

public class OrderQueryService : IOrderQueryService
{
    private static readonly Expression<Func<Order, OrderListItemDto>> MapToListItemExpression = o => new OrderListItemDto(
        o.Id,
        o.OrderNumber,
        o.PlatformType,
        o.CustomerName,
        o.CustomerPhone,
        o.TotalAmount,
        o.Currency,
        o.Status,
        o.CancellationReason,
        o.IsSyncedToStore,
        o.CreatedAt,
        o.PaymentStatus,
        o.VoiceCallStatus);

    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantProvider _tenantProvider;

    public OrderQueryService(IUnitOfWork unitOfWork, ITenantProvider tenantProvider)
    {
        _unitOfWork = unitOfWork;
        _tenantProvider = tenantProvider;
    }

    public async Task<Result<DashboardStatsDto>> GetDashboardStatsAsync(CancellationToken cancellationToken = default)
    {
        if (_tenantProvider.CurrentTenantId is not Guid tenantId)
            return Result<DashboardStatsDto>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var tenant = await _unitOfWork.Tenants.GetByIdAsync(tenantId, cancellationToken);
        if (tenant is null)
            return Result<DashboardStatsDto>.Failure("Tenant not found.", ErrorCodes.NotFound);

        var statusCounts = await _unitOfWork.Orders.Query()
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var paidOnlineCount = await _unitOfWork.Orders.Query()
            .CountAsync(o => o.PaymentStatus == OrderPaymentStatus.PaidOnline, cancellationToken);

        var voiceConfirmedCount = await _unitOfWork.Orders.Query()
            .CountAsync(o => o.VoiceCallStatus == VoiceCallStatus.ConfirmedByVoice, cancellationToken);

        var total = statusCounts.Sum(x => x.Count);
        var confirmed = statusCounts.FirstOrDefault(x => x.Status == OrderStatus.Confirmed)?.Count ?? 0;
        var cancelled = statusCounts.Where(x => x.Status is OrderStatus.Cancelled or OrderStatus.AwaitingCancellationReason).Sum(x => x.Count);
        var support = statusCounts.FirstOrDefault(x => x.Status == OrderStatus.SupportRequested)?.Count ?? 0;
        var pending = statusCounts.Where(x => x.Status is OrderStatus.Pending or OrderStatus.ConfirmationSent or OrderStatus.Failed).Sum(x => x.Count);

        var rate = total > 0 ? Math.Round((double)confirmed / total * 100, 1) : 0;

        return Result<DashboardStatsDto>.Success(new DashboardStatsDto(
            TotalOrders: total,
            ConfirmedOrders: confirmed,
            CancelledOrders: cancelled,
            SupportRequestedOrders: support,
            PendingOrders: pending,
            ConfirmationRatePercent: rate,
            UsedMessagesThisMonth: tenant.UsedMessagesThisMonth,
            MonthlyMessageQuota: tenant.MonthlyMessageQuota,
            PaidOnlineOrders: paidOnlineCount,
            VoiceFallbackConfirmedOrders: voiceConfirmedCount,
            CurrentBundle: tenant.CurrentBundle));
    }

    public async Task<Result<IReadOnlyList<OrderListItemDto>>> GetOrdersAsync(
        OrderStatus? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        if (_tenantProvider.CurrentTenantId is null)
            return Result<IReadOnlyList<OrderListItemDto>>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var query = ApplyStatusFilter(_unitOfWork.Orders.Query(), statusFilter);

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .Select(MapToListItemExpression)
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<OrderListItemDto>>.Success(orders);
    }

    public async Task<Result<PagedResult<OrderListItemDto>>> GetOrdersPagedAsync(
        OrderQueryParameters filter,
        CancellationToken cancellationToken = default)
    {
        if (_tenantProvider.CurrentTenantId is null)
            return Result<PagedResult<OrderListItemDto>>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var query = ApplyStatusFilter(_unitOfWork.Orders.Query(), filter.Status);
        query = ApplySearchFilter(query, filter.Search);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(MapToListItemExpression)
            .ToListAsync(cancellationToken);

        return Result<PagedResult<OrderListItemDto>>.Success(new PagedResult<OrderListItemDto>
        {
            Items = items,
            PageNumber = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = totalCount
        });
    }

    public async Task<Result<OrderDetailsDto>> GetOrderDetailsAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await _unitOfWork.Orders.Query()
            .Include(o => o.Items)
            .Include(o => o.StatusHistories)
            .Include(o => o.MessageLogs)
            .Include(o => o.VoiceCallLogs)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return Result<OrderDetailsDto>.Failure("Order not found.", ErrorCodes.NotFound);

        var dto = new OrderDetailsDto(
            order.Id,
            order.OrderNumber,
            order.ExternalOrderId,
            order.PlatformType,
            order.CustomerName,
            order.CustomerPhone,
            order.TotalAmount,
            order.Currency,
            order.Status,
            order.CancellationReason,
            order.CustomerNotes,
            order.IsSyncedToStore,
            order.SyncedToStoreAt,
            order.CreatedAt,
            order.Items.Select(i => new ParsedOrderItemDto(i.ProductName, i.Variant, i.Quantity, i.UnitPrice)).ToList(),
            order.StatusHistories.OrderBy(h => h.CreatedAt).Select(h => new OrderHistoryItemDto(h.FromStatus, h.ToStatus, h.Note, h.ChangedBy, h.CreatedAt)).ToList(),
            order.MessageLogs.OrderBy(m => m.CreatedAt).Select(m => new OrderMessageLogDto(m.Direction, m.Content, m.InteractiveAction, m.Status, m.CreatedAt)).ToList(),
            order.PaymentStatus,
            order.PrepaidDiscountPercent,
            order.DiscountedTotalAmount,
            order.PaymentCheckoutUrl,
            order.PaidWithMethod,
            order.PaymentTransactionId,
            order.PaidAt,
            order.VoiceCallStatus,
            order.VoiceFallbackReason,
            order.VoiceCallAttemptedAt,
            order.VoiceCallLogs.OrderByDescending(v => v.CreatedAt).Select(v => new VoiceCallLogDto(
                v.Id,
                v.OrderId,
                order.OrderNumber,
                v.CustomerPhone,
                v.Reason,
                v.Status,
                v.Transcript,
                v.CustomerDecisionNote,
                v.DurationSeconds,
                v.CreatedAt)).ToList());

        return Result<OrderDetailsDto>.Success(dto);
    }

    private static IQueryable<Order> ApplyStatusFilter(IQueryable<Order> query, OrderStatus? statusFilter)
    {
        if (!statusFilter.HasValue)
            return query;

        return statusFilter.Value switch
        {
            OrderStatus.Cancelled or OrderStatus.AwaitingCancellationReason =>
                query.Where(o => o.Status == OrderStatus.Cancelled || o.Status == OrderStatus.AwaitingCancellationReason),
            OrderStatus.Pending or OrderStatus.ConfirmationSent or OrderStatus.Failed =>
                query.Where(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.ConfirmationSent || o.Status == OrderStatus.Failed),
            _ => query.Where(o => o.Status == statusFilter.Value)
        };
    }

    private static IQueryable<Order> ApplySearchFilter(IQueryable<Order> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = search.Trim().TrimStart('#');
        return query.Where(o =>
            o.OrderNumber.Contains(term) ||
            o.CustomerName.Contains(term) ||
            o.CustomerPhone.Contains(term) ||
            (o.CancellationReason != null && o.CancellationReason.Contains(term)));
    }
}
