using System.Text.Json;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace JobHunting.Infrastructure.Persistence.Configurations;

public sealed class UserCareerPreferenceConfiguration : IEntityTypeConfiguration<UserCareerPreference>
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    public void Configure(EntityTypeBuilder<UserCareerPreference> builder)
    {
        builder.ToTable("tblUserCareerPreference");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion(id => id.Value, value => new CareerPreferenceId(value));
        builder.Property(x => x.UserId).HasConversion(id => id.Value, value => new UserId(value)).IsRequired();
        builder.HasOne(x => x.User).WithOne().HasForeignKey<UserCareerPreference>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.Course).HasMaxLength(120);
        builder.Property(x => x.ExperienceLevel);
        JsonCollection(builder.Property(x => x.CareerGoals));
        JsonCollection(builder.Property(x => x.Industries));
        JsonCollection(builder.Property(x => x.Roles));
        JsonCollection(builder.Property(x => x.EmploymentTypes));
        JsonCollection(builder.Property(x => x.WorkArrangements));
        JsonCollection(builder.Property(x => x.Locations));
        builder.Property(x => x.CreatedAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.UpdatedAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.CompletedAt).HasConversion(UtcDateTimeConverter.Instance);
        builder.Property(x => x.SkippedAt).HasConversion(UtcDateTimeConverter.Instance);
    }

    private static void JsonCollection<T>(PropertyBuilder<IReadOnlyList<T>> property)
    {
        property.HasColumnType("nvarchar(max)").IsRequired();
        property.HasConversion(new ValueConverter<IReadOnlyList<T>, string>(
            value => JsonSerializer.Serialize(value, JsonOptions),
            json => Array.AsReadOnly(JsonSerializer.Deserialize<T[]>(json, JsonOptions) ?? Array.Empty<T>())));
        property.Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<T>>(
            (left, right) => left!.SequenceEqual(right!),
            values => values.Aggregate(0, (hash, value) => HashCode.Combine(hash, value)),
            values => Array.AsReadOnly(values.ToArray())));
    }
}
