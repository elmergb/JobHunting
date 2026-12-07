using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Infrastructure.Persistence.Configurations
{
    public class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
    {
        public void Configure(EntityTypeBuilder<JobApplication> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property<int?>("LegacyStatus");
            builder.Property<DateTime?>("LegacyAppliedDate");

            // Ignore read-only properties that are just accessors
            builder.Ignore(x => x.Interviews);
            builder.Ignore(x => x.History);

            builder.Property(x => x.Id)
                .HasConversion(
                    id => id.Value,           
                    value => new ApplicationId(value));  


            builder.Property(x => x.CompanyId)
                .HasConversion(
                    id => id.Value,
                    value => new CompanyId(value));

            builder.Property(x => x.EmploymentType).HasConversion<int?>();

            builder.OwnsOne(x => x.SalaryExpectation, money =>
            {
                money.Property(m => m.Amount)
                    .HasColumnName("SalaryExpectationAmount");
                money.Property(m => m.Currency)
                    .HasColumnName("SalaryExpectationCurrency");
            });

            builder.OwnsOne(x => x.PostedSalaryRange, money =>
            {
                money.Property(m => m.Amount)
                    .HasColumnName("PostedSalaryMin");
                money.Property(m => m.Currency)
                    .HasColumnName("PostedSalaryCurrency");
            });

            builder.OwnsOne(x => x.Location, location =>
            {
                location.Property(x => x.City).HasColumnName("ApplicationLocationCity");
                location.Property(x => x.State).HasColumnName("ApplicationLocationState");
                location.Property(x => x.Country).HasColumnName("ApplicationLocationCountry");
                location.Property(x => x.IsRemote).HasColumnName("ApplicationLocationIsRemote");
            });

            builder.OwnsOne(x => x.Source, source =>
            {
                source.Property(s => s.Type).HasColumnName("SourceType");
                source.Property(s => s.Url).HasColumnName("SourceUrl");
                source.Property(s => s.ReferralContactName).HasColumnName("SourceReferralName");
            });

            builder.HasMany(typeof(Interview), "_interviews") 
                .WithOne()
                .HasForeignKey("ApplicationId")  
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(typeof(StatusChange), "_history")
                .WithOne()
                .HasForeignKey("ApplicationId")
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.Offer)
                .WithOne()
                .HasForeignKey<Offer>("ApplicationId")
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(x => x.UserId);     
            builder.HasIndex(x => x.Status);       
            builder.HasIndex(x => x.AppliedDate);
        }
    }
}
