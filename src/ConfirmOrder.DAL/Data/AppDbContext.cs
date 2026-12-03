using System.Linq.Expressions;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace ConfirmOrder.DAL.Data;

public class AppDbContext : DbContext
{
    private readonly ITenantProvider? _tenantProvider;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantProvider? tenantProvider = null)
        : base(options)
    {
        _tenantProvider = tenantProvider;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<TenantIntegration> TenantIntegrations => Set<TenantIntegration>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<MessageLog> MessageLogs => Set<MessageLog>();
    public DbSet<CustomerConversationState> CustomerConversationStates => Set<CustomerConversationState>();
    public DbSet<VoiceCallLog> VoiceCallLogs => Set<VoiceCallLog>();

    private Guid? CurrentTenantId => _tenantProvider?.CurrentTenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplyTenantQueryFilters(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = DateTime.UtcNow;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyTenantQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var tenantIdProperty = Expression.Property(parameter, nameof(ITenantEntity.TenantId));
            var currentTenantProp = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));

            var isNullCheck = Expression.Equal(currentTenantProp, Expression.Constant(null, typeof(Guid?)));
            var tenantIdAsNullable = Expression.Convert(tenantIdProperty, typeof(Guid?));
            var tenantMatch = Expression.Equal(tenantIdAsNullable, currentTenantProp);

            var filterBody = Expression.OrElse(isNullCheck, tenantMatch);
            var lambda = Expression.Lambda(filterBody, parameter);

            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
        }
    }
}
