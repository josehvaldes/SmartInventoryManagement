using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;

namespace SmartInventory.Identity.Infrastructure.Data.Context
{
    public class AuthDbContext : DbContext, IAuthDbContext
    {
        public interface IAuthConfiguration { }

        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

        public DbSet<Tenant> Tenants => Set<Tenant>();
        public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();

        public DbSet<TenantRequest> TenantRequests => Set<TenantRequest>();

        public DbSet<ProvisioningOperation> ProvisioningOperations => Set<ProvisioningOperation>();

        public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options) 
        {
            
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthDbContext).Assembly,
                t => t.GetInterfaces().Contains(typeof(IAuthConfiguration))
            );
        }
    }
}
