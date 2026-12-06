using JobHunting.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobHunting.Infrastructure.Persistence.Configurations;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("tblRefreshToken");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CreatedAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.ExpiresAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.ConsumedAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.RevokedAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasOne(x => x.Session).WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.SessionId);
    }
}
