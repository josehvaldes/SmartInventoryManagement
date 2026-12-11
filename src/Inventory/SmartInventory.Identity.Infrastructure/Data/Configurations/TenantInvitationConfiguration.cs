using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Infrastructure.Data.Context;

namespace SmartInventory.Identity.Infrastructure.Data.Configurations
{
    public class TenantInvitationConfiguration : IEntityTypeConfiguration<TenantInvitation>, AuthDbContext.IAuthConfiguration
    {
        public void Configure(EntityTypeBuilder<TenantInvitation> builder)
        {
            builder.ToTable("TenantInvitations", "Auth");

            builder.HasKey(invitation => invitation.Id);

            builder.Property(invitation => invitation.Id)
                .HasDefaultValueSql("NEWSEQUENTIALID()");

            // SHA-256 as upper-case hex: 64 characters.
            builder.Property(invitation => invitation.InvitationCodeHash)
                .IsRequired()
                .HasMaxLength(64);

            builder.Property(invitation => invitation.ExpiresAt)
                .IsRequired();

            builder.Property(invitation => invitation.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            // The activation code is looked up by its hash.
            builder.HasIndex(invitation => invitation.InvitationCodeHash)
                .IsUnique()
                .HasDatabaseName("IX_TenantInvitations_InvitationCodeHash");

            // One invitation per tenant request; also guards against concurrent invitation jobs.
            builder.HasIndex(invitation => invitation.TenantRequestId)
                .IsUnique()
                .HasDatabaseName("IX_TenantInvitations_TenantRequestId");

            builder.HasOne<TenantRequest>()
                .WithOne(request => request.Invitation)
                .HasForeignKey<TenantInvitation>(invitation => invitation.TenantRequestId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
