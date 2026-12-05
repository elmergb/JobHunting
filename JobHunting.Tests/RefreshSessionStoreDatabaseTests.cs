using JobHunting.Domain.Entities;
using JobHunting.Infrastructure.Persistence;
using JobHunting.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JobHunting.Tests;

public class RefreshSessionStoreDatabaseTests
{
    [SqlServerFact]
    public async Task RotationReuseAndRevocationPersistInSqlServerWhenConfigured()
    {
        var database = $"JobHuntingAuthTest_{Guid.NewGuid():N}";
        var connectionTemplate = Environment.GetEnvironmentVariable("JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE");
        if (connectionTemplate is null || !connectionTemplate.Contains("{database}", StringComparison.Ordinal))
            throw new InvalidOperationException("Test connection template must contain {database} for an isolated database.");
        var connection = connectionTemplate.Replace("{database}", database, StringComparison.Ordinal);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        try
        {
            var user = User.Create("Test", null, "User", $"{Guid.NewGuid():N}@example.test", "test-hash");
            db.Users.Add(user);
            await db.SaveChangesAsync();
            var now = DateTime.UtcNow;
            var store = new RefreshSessionStore(db);
            var session = await store.CreateAsync(user.Id.Value, "old-hash", now, now.AddDays(30), now.AddDays(7), default);
            var otherSession = await store.CreateAsync(user.Id.Value, "other-hash", now, now.AddDays(30), now.AddDays(7), default);

            var rotated = await store.RotateAsync("old-hash", "new-hash", now.AddMinutes(1), TimeSpan.FromDays(7), default);
            Assert.Equal(session, rotated?.SessionId);
            Assert.True(await store.IsActiveAsync(session, now.AddMinutes(1), default));
            Assert.Null(await store.RotateAsync("old-hash", "another-hash", now.AddMinutes(2), TimeSpan.FromDays(7), default));
            Assert.False(await store.IsActiveAsync(session, now.AddMinutes(2), default));
            Assert.True(await store.IsActiveAsync(otherSession, now.AddMinutes(2), default));

            await store.RevokeAllAsync(user.Id.Value, now.AddMinutes(3), default);
            Assert.False(await store.IsActiveAsync(otherSession, now.AddMinutes(3), default));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE")))
            Skip = "Requires JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE and an accessible SQL Server.";
    }
}
