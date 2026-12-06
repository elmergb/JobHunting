using System.Reflection;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.AspNetCore.Identity;

namespace JobHunting.Tests;

public class ChangePasswordTests
{
    [Fact]
    public async Task SuccessHashesPasswordAndRevokesAllSessionsInTransaction()
    {
        var (service, user, hasher, unit, sessions) = Setup();
        using var cancellation = new CancellationTokenSource();

        var result = await service.ChangePasswordAsync(new ChangeProfile.ChangePassword("old-password", "new-password", "new-password"), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, user.PasswordHash, "new-password"));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash, "old-password"));
        Assert.Equal(1, unit.SaveCount);
        Assert.True(unit.Committed);
        Assert.Equal(user.Id.Value, sessions.RevokedUserId);
        Assert.Equal(cancellation.Token, sessions.Cancellation);
    }

    [Theory]
    [InlineData("wrong-password", "new-password", "new-password")]
    [InlineData("old-password", "short", "short")]
    [InlineData("old-password", "new-password", "different-password")]
    [InlineData("old-password", "old-password", "old-password")]
    [InlineData("", "new-password", "new-password")]
    public async Task InvalidRequestsDoNotSaveOrRevoke(string current, string next, string confirmation)
    {
        var (service, user, hasher, unit, sessions) = Setup();
        var result = await service.ChangePasswordAsync(new ChangeProfile.ChangePassword(current, next, confirmation));

        Assert.True(result.IsFailure);
        Assert.Equal(0, unit.SaveCount);
        Assert.Null(sessions.RevokedUserId);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, user.PasswordHash, "old-password"));
    }

    [Fact]
    public async Task MissingAuthenticatedUserCannotChangePassword()
    {
        var (service, _, _, unit, sessions) = Setup(authenticated: false);
        var result = await service.ChangePasswordAsync(new ChangeProfile.ChangePassword("old-password", "new-password", "new-password"));
        Assert.True(result.IsFailure);
        Assert.Equal("Not authenticated", result.Error?.Message);
        Assert.Equal(0, unit.SaveCount);
        Assert.Null(sessions.RevokedUserId);
    }

    [Fact]
    public async Task RevocationFailureDoesNotCommitTransaction()
    {
        var (service, _, _, unit, sessions) = Setup();
        sessions.FailRevocation = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ChangePasswordAsync(new ChangeProfile.ChangePassword("old-password", "new-password", "new-password")));

        Assert.Equal(1, unit.SaveCount);
        Assert.False(unit.Committed);
    }

    private static (UserService Service, User User, PasswordHasher<User> Hasher, FakeUnitOfWork Unit, FakeSessions Sessions) Setup(bool authenticated = true)
    {
        var user = User.Create("Test", null, "User", "test@example.test", "");
        var hasher = new PasswordHasher<User>();
        user.SetPassword(hasher.HashPassword(user, "old-password"));
        var repository = DispatchProxy.Create<IUserRepository, UserRepositoryProxy>();
        ((UserRepositoryProxy)repository).User = user;
        var unit = new FakeUnitOfWork();
        var sessions = new FakeSessions();
        var current = new FakeCurrentUser { UserId = authenticated ? user.Id.Value.ToString() : null };
        return (new UserService(repository, hasher, current, unit, sessions, null!), user, hasher, unit, sessions);
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public string? UserId { get; init; }
        public bool IsAuthenticated => UserId is not null;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public bool Committed { get; private set; }
        public async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
        {
            var result = await action();
            Committed = true;
            return result;
        }
        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class FakeSessions : IRefreshSessionStore
    {
        public Guid? RevokedUserId { get; private set; }
        public CancellationToken Cancellation { get; private set; }
        public bool FailRevocation { get; set; }
        public Task RevokeAllAsync(Guid userId, DateTime now, CancellationToken ct)
        {
            if (FailRevocation) throw new InvalidOperationException("Test failure");
            RevokedUserId = userId;
            Cancellation = ct;
            return Task.CompletedTask;
        }
        public Task<Guid> CreateAsync(Guid userId, string tokenHash, DateTime now, DateTime absoluteExpiry, DateTime tokenExpiry, CancellationToken ct, string? userAgent = null) => throw new NotSupportedException();
        public Task<IReadOnlyList<AuthSession>> GetActiveAsync(Guid userId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RevokeOwnedAsync(Guid userId, Guid sessionId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RevokeOthersAsync(Guid userId, Guid currentSessionId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<(Guid UserId, Guid SessionId)?> RotateAsync(string oldHash, string newHash, DateTime now, TimeSpan tokenLifetime, CancellationToken ct) => throw new NotSupportedException();
        public Task<DateTime> GetSessionExpiryAsync(string tokenHash, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsActiveAsync(Guid sessionId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task RevokeAsync(string tokenHash, DateTime now, CancellationToken ct) => throw new NotSupportedException();
    }

    public class UserRepositoryProxy : DispatchProxy
    {
        public User? User { get; set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(IUserRepository.GetByIdAsync) => Task.FromResult(User),
            _ => throw new NotSupportedException(method?.Name)
        };
    }
}
