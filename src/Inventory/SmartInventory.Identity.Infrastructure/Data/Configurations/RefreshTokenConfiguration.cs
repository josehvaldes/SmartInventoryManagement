using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Infrastructure.Data.Context;

namespace SmartInventory.Infrastructure.Data.Configurations
{
    public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>, AuthDbContext.IAuthConfiguration
    {
        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            builder.ToTable("RefreshTokens", "Auth");

            builder.HasKey(rt => rt.Id);

            builder.Property(rt => rt.Id)
                .HasDefaultValueSql("NEWSEQUENTIALID()");

            // SHA-256 in hex; the raw token is never stored.
            builder.Property(rt => rt.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            builder.HasIndex(rt => rt.TokenHash)
                .IsUnique();

            builder.Property(rt => rt.FamilyId).IsRequired();

            // The reuse check revokes the active tokens of a family.
            builder.HasIndex(rt => rt.FamilyId);

            builder.Property(rt => rt.ExpiresAt).IsRequired();
            builder.Property(rt => rt.CreatedAt).IsRequired();
            builder.Property(rt => rt.IsRevoked).IsRequired();

            builder.Property(rt => rt.ReplacedByTokenHash)
                .HasMaxLength(64);

            builder.HasOne(rt => rt.User)
                .WithMany()
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<Tenant>()
                .WithMany()
                .HasForeignKey(rt => rt.TenantId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
