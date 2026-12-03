using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class MessageLog : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public MessageDirection Direction { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public CustomerActionType? InteractiveAction { get; set; }
    public string? ExternalMessageId { get; set; }
    public MessageStatus Status { get; set; } = MessageStatus.Queued;
    public string? ErrorDetails { get; set; }
    public int RetryCount { get; set; }
    public DateTime? SentAt { get; set; }

    public Order Order { get; set; } = null!;

    public static MessageLog CreateInbound(
        Guid tenantId,
        Guid orderId,
        string phoneNumber,
        string content,
        CustomerActionType actionType,
        string? externalMessageId)
    {
        return new MessageLog
        {
            TenantId = tenantId,
            OrderId = orderId,
            Direction = MessageDirection.Inbound,
            PhoneNumber = phoneNumber,
            Content = content,
            InteractiveAction = actionType,
            ExternalMessageId = externalMessageId,
            Status = MessageStatus.Read,
            SentAt = DateTime.UtcNow
        };
    }

    public static MessageLog CreateOutbound(
        Guid tenantId,
        Guid orderId,
        string phoneNumber,
        string content,
        Result<string> sendResult)
    {
        return new MessageLog
        {
            TenantId = tenantId,
            OrderId = orderId,
            Direction = MessageDirection.Outbound,
            PhoneNumber = phoneNumber,
            Content = content,
            ExternalMessageId = sendResult.IsSuccess ? sendResult.Value : null,
            Status = sendResult.IsSuccess ? MessageStatus.Sent : MessageStatus.Failed,
            ErrorDetails = sendResult.Error,
            SentAt = sendResult.IsSuccess ? DateTime.UtcNow : null
        };
    }
}
