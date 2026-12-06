using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace JobHunting.Infrastructure.Persistence.Configurations;

internal static class UtcDateTimeConverter
{
    // SQL Server datetime2 retains the clock value, but not DateTime.Kind.
    internal static readonly ValueConverter<DateTime, DateTime> Instance = new(
        value => RequireUtc(value),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTime RequireUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : throw new InvalidOperationException("Authentication timestamps must be UTC.");
}
