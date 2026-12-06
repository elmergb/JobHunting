using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobHunting.Infrastructure.Persistence.Configurations;

public sealed class JobPostingConfiguration : IEntityTypeConfiguration<JobPosting>
{
    public void Configure(EntityTypeBuilder<JobPosting> builder)
    {
        builder.ToTable("tblJobPosting");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion(id => id.Value, value => new JobPostingId(value));
        builder.Property(x => x.CompanyId).HasConversion(id => id.Value, value => new CompanyId(value));
        builder.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).IsRequired();
        builder.Property(x => x.Industry).HasMaxLength(100);
        builder.Property(x => x.Category).HasMaxLength(100);
        builder.Property(x => x.City).HasMaxLength(120);
        builder.Property(x => x.State).HasMaxLength(120);
        builder.Property(x => x.Country).HasMaxLength(120);
        builder.Property(x => x.EligibilityRequirements).HasMaxLength(2000);
        builder.Property(x => x.ApplicationUrl).HasMaxLength(2048);
        builder.Property(x => x.CanonicalUrl).HasMaxLength(2048);
        builder.Property(x => x.ProviderKey).HasMaxLength(100);
        builder.Property(x => x.ExternalPostingId).HasMaxLength(450);
        builder.OwnsOne(x => x.Compensation, money =>
        {
            money.Property(x => x.Kind).HasColumnName("CompensationKind");
            money.Property(x => x.Minimum).HasColumnName("CompensationMinimum").HasPrecision(18, 2);
            money.Property(x => x.Maximum).HasColumnName("CompensationMaximum").HasPrecision(18, 2);
            money.Property(x => x.FixedAmount).HasColumnName("CompensationFixed").HasPrecision(18, 2);
            money.Property(x => x.Allowance).HasColumnName("CompensationAllowance").HasPrecision(18, 2);
            money.Property(x => x.Currency).HasColumnName("CompensationCurrency").HasMaxLength(3);
            money.Property(x => x.Period).HasColumnName("CompensationPeriod");
        });
        builder.Navigation(x => x.Compensation).IsRequired();
        builder.HasIndex(x => new { x.ProviderKey, x.ExternalPostingId }).IsUnique()
            .HasFilter("[ProviderKey] IS NOT NULL AND [ExternalPostingId] IS NOT NULL");
        builder.HasIndex(x => new { x.Availability, x.PublishedAt });
        builder.HasIndex(x => new { x.EmploymentType, x.WorkType });
        builder.HasIndex(x => x.CompanyId);
        builder.HasIndex(x => x.ClosingAt);
    }
}
