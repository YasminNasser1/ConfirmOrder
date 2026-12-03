using ConfirmOrder.DAL.Data;
using ConfirmOrder.DAL.Entities;

namespace ConfirmOrder.DAL.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
        Tenants = new Repository<Tenant>(context);
        Users = new Repository<User>(context);
        TenantIntegrations = new Repository<TenantIntegration>(context);
        Orders = new Repository<Order>(context);
        OrderItems = new Repository<OrderItem>(context);
        OrderStatusHistories = new Repository<OrderStatusHistory>(context);
        MessageLogs = new Repository<MessageLog>(context);
        ConversationStates = new Repository<CustomerConversationState>(context);
        VoiceCallLogs = new Repository<VoiceCallLog>(context);
    }

    public IRepository<Tenant> Tenants { get; }
    public IRepository<User> Users { get; }
    public IRepository<TenantIntegration> TenantIntegrations { get; }
    public IRepository<Order> Orders { get; }
    public IRepository<OrderItem> OrderItems { get; }
    public IRepository<OrderStatusHistory> OrderStatusHistories { get; }
    public IRepository<MessageLog> MessageLogs { get; }
    public IRepository<CustomerConversationState> ConversationStates { get; }
    public IRepository<VoiceCallLog> VoiceCallLogs { get; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => _context.SaveChangesAsync(cancellationToken);

    public void Dispose() => _context.Dispose();
}
