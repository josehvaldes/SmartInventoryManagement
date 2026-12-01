using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Infrastructure.Data.Context;

namespace SmartInventory.Identity.Infrastructure.Data.Configurations
{
    public class ProvisioningOperationConfiguration : IEntityTypeConfiguration<ProvisioningOperation>, AuthDbContext.IAuthConfiguration
    {
        public void Configure(EntityTypeBuilder<ProvisioningOperation> builder)
        {
            builder.ToTable("ProvisioningOperations", "Auth");

            builder.HasKey(operation => operation.Id);

            builder.Property(operation => operation.Id)
                .HasDefaultValueSql("NEWSEQUENTIALID()");

            builder.Property(operation => operation.TenantRequestId)
                .IsRequired();

            builder.Property(operation => operation.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(operation => operation.ErrorMessage)
                .IsRequired();

            builder.Property(operation => operation.FormContent)
                .IsRequired();

            builder.HasOne<TenantRequest>()
                .WithMany()
                .HasForeignKey(operation => operation.TenantRequestId)
                .HasConstraintName("FK_ProvisioningOperations_TenantRequests")
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(operation => operation.TenantRequestId)
                .HasDatabaseName("IX_ProvisioningOperations_TenantRequestId");
        }
    }
}
