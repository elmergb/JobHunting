using JobHunting.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobHunting.Infrastructure.Persistence.Configurations;

public sealed class AuthSessionConfiguration : IEntityTypeConfiguration<AuthSession>
{
    public void Configure(EntityTypeBuilder<AuthSession> builder)
    {
        builder.ToTable("tblAuthSession");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UserAgent).HasMaxLength(256);
        builder.HasIndex(x => new { x.UserId, x.RevokedAt, x.ExpiresAt });
        builder.Property(x => x.UserId).HasConversion(id => id.Value, value => new JobHunting.Domain.Primatives.UserId(value));
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.UserId);
    }
}
