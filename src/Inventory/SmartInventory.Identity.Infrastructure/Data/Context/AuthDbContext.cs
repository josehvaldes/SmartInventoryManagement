using MediatR;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Events;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;

namespace SmartInventory.Identity.Infrastructure.Data.Context
{
    public class AuthDbContext : DbContext, IAuthDbContext
    {
        public interface IAuthConfiguration { }

        private readonly IMediator? _mediator;
        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();

        public DbSet<TenantRequest> TenantRequests => Set<TenantRequest>();
        public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();

        public DbSet<ProvisioningOperation> ProvisioningOperations => Set<ProvisioningOperation>();

        public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options) 
        {
            
        }

        public AuthDbContext(DbContextOptions<AuthDbContext> options, IMediator? mediator = null) : base(options)
        {
            _mediator = mediator;
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthDbContext).Assembly,
                t => t.GetInterfaces().Contains(typeof(IAuthConfiguration))
            );
        }

        public async override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) 
        {
            var domainEventEntities = ChangeTracker
                .Entries<BaseEntity>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .ToList();

            var domainEvents = domainEventEntities
                .SelectMany(e => e.Entity.DomainEvents)
                .ToList();

            domainEventEntities.ForEach(e => e.Entity.ClearDomainEvents());

            var result = await base.SaveChangesAsync(cancellationToken);

            if (_mediator is not null)
            {
                foreach (var domainEvent in domainEvents)
                {
                    await _mediator.Publish(domainEvent, cancellationToken);
                }
            }

            return result;
        }
    }
}
