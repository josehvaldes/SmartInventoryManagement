using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Infrastructure.Data.Context;

namespace SmartInventory.Identity.Infrastructure.Data.Configurations
{
    public class TenantRequestConfiguration : IEntityTypeConfiguration<TenantRequest>, AuthDbContext.IAuthConfiguration
    {
        public void Configure(EntityTypeBuilder<TenantRequest> builder)
        {
            builder.ToTable("TenantRequests", "Auth");

            builder.HasKey(request => request.Id);

            builder.Property(request => request.Id)
                .HasDefaultValueSql("NEWSEQUENTIALID()");

            builder.Property(request => request.OwnerName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(request => request.OwnerEmail)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(request => request.TenantName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(request => request.Slug)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(request => request.PhoneNumber)
                .IsRequired()
                .HasMaxLength(16);

            builder.Property(request => request.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(request => request.ErrorMessage)
                .IsRequired();

            builder.Property(request => request.InvitationCode)
                .IsRequired()
                .HasMaxLength(256);

            // Existing rows get the migration time as their creation date.
            builder.Property(request => request.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(request => request.DecidedById)
                .HasMaxLength(100);

            builder.Property(request => request.DecidedBy)
                .HasMaxLength(256);

            builder.Property(request => request.DecisionReason)
                .HasMaxLength(500);

            builder.HasIndex(request => request.Slug)
                .HasDatabaseName("IX_TenantRequests_Slug");
        }
    }
}
