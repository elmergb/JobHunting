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
            var session = await store.CreateAsync(user.Id.Value, "old-hash", now, now.AddDays(30), now.AddDays(7), default, "Test browser");
            var otherSession = await store.CreateAsync(user.Id.Value, "other-hash", now, now.AddDays(30), now.AddDays(7), default);
            var thirdSession = await store.CreateAsync(user.Id.Value, "third-hash", now, now.AddDays(30), now.AddDays(7), default);
            var stranger = User.Create("Other", null, "User", $"{Guid.NewGuid():N}@example.test", "test-hash");
            db.Users.Add(stranger);
            await db.SaveChangesAsync();
            var active = await store.GetActiveAsync(user.Id.Value, now, default);
            Assert.Equal(3, active.Count);
            Assert.Contains(active, x => x.Id == session && x.UserAgent == "Test browser");
            Assert.Empty(await store.GetActiveAsync(stranger.Id.Value, now, default));
            Assert.False(await store.RevokeOwnedAsync(stranger.Id.Value, otherSession, now, default));
            Assert.True(await store.IsActiveAsync(otherSession, now.AddMinutes(1), default));
            Assert.Equal(now, (await db.AuthSessions.AsNoTracking().SingleAsync(x => x.Id == otherSession)).LastActiveAt);
            Assert.True(await store.IsActiveAsync(otherSession, now.AddMinutes(6), default));
            Assert.Equal(now.AddMinutes(6), (await db.AuthSessions.AsNoTracking().SingleAsync(x => x.Id == otherSession)).LastActiveAt);

            var rotated = await store.RotateAsync("old-hash", "new-hash", now.AddMinutes(7), TimeSpan.FromDays(7), default);
            Assert.Equal(session, rotated?.SessionId);
            Assert.Equal(now, (await db.AuthSessions.AsNoTracking().SingleAsync(x => x.Id == session)).CreatedAt);
            Assert.Equal(now.AddMinutes(7), (await db.AuthSessions.AsNoTracking().SingleAsync(x => x.Id == session)).LastActiveAt);
            Assert.True(await store.IsActiveAsync(session, now.AddMinutes(7), default));
            Assert.Null(await store.RotateAsync("old-hash", "another-hash", now.AddMinutes(8), TimeSpan.FromDays(7), default));
            Assert.False(await store.IsActiveAsync(session, now.AddMinutes(8), default));
            Assert.True(await store.IsActiveAsync(otherSession, now.AddMinutes(8), default));

            Assert.True(await store.RevokeOwnedAsync(user.Id.Value, thirdSession, now.AddMinutes(8), default));
            Assert.False(await store.IsActiveAsync(thirdSession, now.AddMinutes(8), default));
            Assert.Null(await store.RotateAsync("third-hash", "third-next", now.AddMinutes(8), TimeSpan.FromDays(7), default));
            var extraSession = await store.CreateAsync(user.Id.Value, "extra-hash", now, now.AddDays(30), now.AddDays(7), default);
            Assert.True(await store.RevokeOthersAsync(user.Id.Value, otherSession, now.AddMinutes(9), default));
            Assert.True(await store.IsActiveAsync(otherSession, now.AddMinutes(9), default));
            Assert.False(await store.IsActiveAsync(extraSession, now.AddMinutes(9), default));
            Assert.Single(await store.GetActiveAsync(user.Id.Value, now.AddMinutes(9), default));
            Assert.Empty(await store.GetActiveAsync(user.Id.Value, now.AddDays(31), default));

            await store.RevokeAllAsync(user.Id.Value, now.AddMinutes(10), default);
            Assert.False(await store.IsActiveAsync(otherSession, now.AddMinutes(10), default));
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
