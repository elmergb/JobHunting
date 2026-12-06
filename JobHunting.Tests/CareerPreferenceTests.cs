using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Infrastructure.Persistence;
using JobHunting.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace JobHunting.Tests;

public sealed class CareerPreferenceTests
{
    [Fact]
    public void ValidatesSelectionsWithoutPartiallyChangingEntity()
    {
        var preference = UserCareerPreference.Pending(UserId.New(), DateTime.UtcNow);
        preference.Update(" Information Technology ", ExperienceLevel.Student,
            [CareerGoal.Internship], [" Technology "], ["Developer"], [EmploymentType.Internship],
            [WorkType.Remote], [" Manila "], DateTime.UtcNow);
        Assert.Equal("Information Technology", preference.Course);
        Assert.Equal("Manila", Assert.Single(preference.Locations));
        Assert.Throws<DomainException>(() => preference.Update("New course", null, null, ["IT", " it "],
            null, null, null, null, DateTime.UtcNow));
        Assert.Equal("Information Technology", preference.Course);
        Assert.Throws<DomainException>(() => preference.Update(null, (ExperienceLevel)99, null, null,
            null, null, null, null, DateTime.UtcNow));
        Assert.Throws<DomainException>(() => preference.Update(null, null, null, null, null,
            [(EmploymentType)99], null, null, DateTime.UtcNow));
        Assert.Throws<DomainException>(() => preference.Update(null, null, null, null, null,
            null, null, Enumerable.Repeat("Location", 9).ToArray(), DateTime.UtcNow));
        Assert.Throws<DomainException>(() => preference.Update(new string('x', 121), null, null,
            null, null, null, null, null, DateTime.UtcNow));
        Assert.Throws<DomainException>(() => preference.Update(null, null,
            [CareerGoal.Internship, CareerGoal.Internship], null, null, null, null, null, DateTime.UtcNow));
        Assert.Throws<DomainException>(() => preference.Update(null, null, null, null, [" "],
            null, null, null, DateTime.UtcNow));
    }

    [Fact]
    public void CompletionAndSkipAreStableAndExclusive()
    {
        var now = DateTime.UtcNow;
        var completed = UserCareerPreference.Pending(UserId.New(), now);
        completed.Complete(now.AddMinutes(1));
        completed.Complete(now.AddMinutes(2));
        Assert.Equal(now.AddMinutes(1), completed.CompletedAt);
        completed.Update(null, null, null, null, null, null, null, null, now.AddMinutes(3));
        Assert.Equal(OnboardingStatus.Completed, completed.Status);
        Assert.Throws<DomainException>(() => completed.Skip(now.AddMinutes(4)));

        var skipped = UserCareerPreference.Pending(UserId.New(), now);
        skipped.Skip(now.AddMinutes(1));
        skipped.Skip(now.AddMinutes(2));
        Assert.Equal(now.AddMinutes(1), skipped.SkippedAt);
        Assert.Throws<DomainException>(() => skipped.Complete(now.AddMinutes(3)));
    }

    [Fact]
    public async Task ServiceUsesAuthenticatedUserAndPreservesStatusOnUpdate()
    {
        var userId = UserId.New();
        var preference = UserCareerPreference.Pending(userId, DateTime.UtcNow);
        var repository = new MemoryPreferenceRepository(preference);
        var unit = new MemoryUnitOfWork();
        var service = new CareerPreferenceService(new CurrentUser(userId.Value.ToString()), repository, unit);

        Assert.Equal(OnboardingStatus.Pending, (await service.GetAsync()).Value!.Status);
        Assert.Equal(userId, repository.LastRequestedUserId);
        Assert.True((await service.UpdateAsync(new SaveCareerPreferencesRequest(Roles: ["QA Tester"]))).IsSuccess);
        Assert.True((await service.CompleteAsync(new SaveCareerPreferencesRequest(Roles: ["Developer"]))).IsSuccess);
        Assert.True(unit.Committed);
        Assert.True((await service.CompleteAsync(new SaveCareerPreferencesRequest())).IsSuccess);
        Assert.True((await service.SkipAsync()).IsFailure);
        Assert.True((await service.UpdateAsync(new SaveCareerPreferencesRequest(Locations: ["Cebu"]))).IsSuccess);
        Assert.Equal(OnboardingStatus.Completed, preference.Status);
        Assert.Equal("Cebu", Assert.Single(preference.Locations));
        Assert.True((await new CareerPreferenceService(new CurrentUser(null), repository, unit).GetAsync()).IsFailure);

        var other = new CareerPreferenceService(new CurrentUser(UserId.New().Value.ToString()), repository, unit);
        Assert.True((await other.GetAsync()).IsFailure);
        Assert.True((await other.SkipAsync()).IsFailure);

        var secondPreference = UserCareerPreference.Pending(UserId.New(), DateTime.UtcNow);
        var skipService = new CareerPreferenceService(new CurrentUser(secondPreference.UserId.Value.ToString()),
            new MemoryPreferenceRepository(secondPreference), unit);
        Assert.Equal(OnboardingStatus.Skipped, (await skipService.SkipAsync()).Value!.Status);
        Assert.True((await skipService.SkipAsync()).IsSuccess);
        Assert.True((await skipService.CompleteAsync(new SaveCareerPreferencesRequest())).IsFailure);
        Assert.Equal(OnboardingStatus.Skipped,
            (await skipService.UpdateAsync(new SaveCareerPreferencesRequest(Course: "Biology"))).Value!.Status);
    }

    [SqlServerFact]
    public async Task MigrationBackfillsAndRegistrationIsAtomicInSqlServer()
    {
        var template = Environment.GetEnvironmentVariable("JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE")!;
        var database = $"JobHuntingCareerTest_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(template.Replace("{database}", database, StringComparison.Ordinal)).Options;
        await using var db = new AppDbContext(options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261206131427_AddJobPostingCatalog");
            var existing = User.Create("Existing", null, "User", "existing@example.test", "hash");
            db.Users.Add(existing);
            await db.SaveChangesAsync();
            await migrator.MigrateAsync();
            db.ChangeTracker.Clear();
            var backfilled = await db.UserCareerPreferences.SingleAsync(x => x.UserId == existing.Id);
            Assert.Equal(OnboardingStatus.Skipped, backfilled.Status);
            Assert.NotNull(backfilled.SkippedAt);
            Assert.Equal(DateTimeKind.Utc, backfilled.CreatedAt.Kind);

            var repository = new UserRepository(db);
            var preferenceRepository = new UserCareerPreferenceRepository(db);
            var service = new UserService(repository, new PasswordHasher<User>(), new CurrentUser(null),
                new EfUnitOfWork(db), null!, preferenceRepository);
            var registered = await service.CreateAsync(new CreateUserRequest("New", null, "User",
                "new@example.test", "test-password"));
            Assert.True(registered.IsSuccess);
            db.ChangeTracker.Clear();
            var createdPreference = await db.UserCareerPreferences.SingleAsync(x => x.UserId == new UserId(registered.Value!.Id));
            Assert.Equal(OnboardingStatus.Pending, createdPreference.Status);

            var userCount = await db.Users.CountAsync();
            var failingService = new UserService(repository, new PasswordHasher<User>(), new CurrentUser(null),
                new EfUnitOfWork(db), null!, new FailingPreferenceRepository());
            await Assert.ThrowsAsync<InvalidOperationException>(() => failingService.CreateAsync(
                new CreateUserRequest("Failed", null, "User", "failed@example.test", "test-password")));
            db.ChangeTracker.Clear();
            Assert.Equal(userCount, await db.Users.CountAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [SqlServerFact]
    public async Task PreferenceServiceScopesAllOperationsToCurrentUser()
    {
        var template = Environment.GetEnvironmentVariable("JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE")!;
        var database = $"JobHuntingCareerScopeTest_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(template.Replace("{database}", database, StringComparison.Ordinal)).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        try
        {
            var first = User.Create("First", null, "User", "first@example.test", "hash");
            var second = User.Create("Second", null, "User", "second@example.test", "hash");
            db.Users.AddRange(first, second);
            db.UserCareerPreferences.AddRange(UserCareerPreference.Pending(first.Id, DateTime.UtcNow),
                UserCareerPreference.Pending(second.Id, DateTime.UtcNow));
            await db.SaveChangesAsync();
            var repo = new UserCareerPreferenceRepository(db);
            var service = new CareerPreferenceService(new CurrentUser(first.Id.Value.ToString()), repo,
                new EfUnitOfWork(db));
            var updated = await service.CompleteAsync(new SaveCareerPreferencesRequest(
                Roles: ["Backend Developer", "QA Tester"], Locations: ["Manila"]));
            Assert.True(updated.IsSuccess);
            Assert.Equal(OnboardingStatus.Completed, updated.Value!.Status);
            Assert.Equal(2, updated.Value.Roles.Count);
            Assert.True((await service.CompleteAsync(new SaveCareerPreferencesRequest())).IsSuccess);
            Assert.True((await service.SkipAsync()).IsFailure);
            Assert.True((await service.UpdateAsync(new SaveCareerPreferencesRequest(
                Industries: ["Technology"]))).IsSuccess);
            db.ChangeTracker.Clear();
            Assert.Equal(OnboardingStatus.Completed,
                (await repo.GetByUserIdAsync(first.Id, default))!.Status);
            var other = (await repo.GetByUserIdAsync(second.Id, default))!;
            Assert.Equal(OnboardingStatus.Pending, other.Status);
            Assert.Empty(other.Roles);
            Assert.True((await new CareerPreferenceService(new CurrentUser(null), repo,
                new EfUnitOfWork(db)).GetAsync()).IsFailure);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class CurrentUser(string? id) : ICurrentUserService
    {
        public string? UserId => id;
        public bool IsAuthenticated => id is not null;
    }

    private sealed class FailingPreferenceRepository : IUserCareerPreferenceRepository
    {
        public Task<UserCareerPreference?> GetByUserIdAsync(UserId userId, CancellationToken ct) =>
            Task.FromResult<UserCareerPreference?>(null);
        public Task AddAsync(UserCareerPreference preference, CancellationToken ct) =>
            throw new InvalidOperationException("Test failure");
    }

    private sealed class MemoryPreferenceRepository(UserCareerPreference preference) : IUserCareerPreferenceRepository
    {
        public UserId? LastRequestedUserId { get; private set; }
        public Task<UserCareerPreference?> GetByUserIdAsync(UserId userId, CancellationToken ct)
        {
            LastRequestedUserId = userId;
            return Task.FromResult<UserCareerPreference?>(userId == preference.UserId ? preference : null);
        }
        public Task AddAsync(UserCareerPreference value, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class MemoryUnitOfWork : IUnitOfWork
    {
        public bool Committed { get; private set; }
        public async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
        {
            var result = await action();
            Committed = true;
            return result;
        }
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(1);
    }
}
