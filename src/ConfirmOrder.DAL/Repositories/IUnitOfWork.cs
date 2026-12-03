using ConfirmOrder.DAL.Entities;

namespace ConfirmOrder.DAL.Repositories;

public interface IUnitOfWork : IDisposable
{
    IRepository<Tenant> Tenants { get; }
    IRepository<User> Users { get; }
    IRepository<TenantIntegration> TenantIntegrations { get; }
    IRepository<Order> Orders { get; }
    IRepository<OrderItem> OrderItems { get; }
    IRepository<OrderStatusHistory> OrderStatusHistories { get; }
    IRepository<MessageLog> MessageLogs { get; }
    IRepository<CustomerConversationState> ConversationStates { get; }
    IRepository<VoiceCallLog> VoiceCallLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
