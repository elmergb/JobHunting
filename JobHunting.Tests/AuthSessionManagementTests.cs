using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Application.Settings;
using JobHunting.Domain.Entities;
using Microsoft.Extensions.Options;

namespace JobHunting.Tests;

public class AuthSessionManagementTests
{
    [Fact]
    public void DeviceDescriptionIsBoundedAndInitialActivityIsRecorded()
    {
        var now = DateTime.UtcNow;
        var session = AuthSession.Create(Guid.NewGuid(), now, now.AddDays(1), "Browser\r\n" + new string('x', 300));
        Assert.Equal(now, session.LastActiveAt);
        Assert.Equal(256, session.UserAgent!.Length);
        Assert.DoesNotContain('\n', session.UserAgent);
    }

    [Fact]
    public async Task ListsOnlyOwnedSessionsAndMarksJwtSessionAsCurrent()
    {
        var owner = Guid.NewGuid();
        var current = AuthSession.Create(owner, DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "Browser A");
        var other = AuthSession.Create(owner, DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "Browser B");
        var store = new SessionStore { Sessions = [current, other] };
        var service = CreateService(owner, current.Id, store);

        var result = await service.GetSessionsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Count);
        Assert.True(result.Value.Single(x => x.Id == current.Id).IsCurrent);
        Assert.False(result.Value.Single(x => x.Id == other.Id).IsCurrent);
        Assert.Equal("Browser A", result.Value.Single(x => x.Id == current.Id).UserAgent);
    }

    [Fact]
    public async Task CannotRevokeAnotherUsersSessionAndKeepsCurrentOnRevokeOthers()
    {
        var owner = Guid.NewGuid();
        var current = AuthSession.Create(owner, DateTime.UtcNow, DateTime.UtcNow.AddDays(1));
        var other = AuthSession.Create(owner, DateTime.UtcNow, DateTime.UtcNow.AddDays(1));
        var stranger = AuthSession.Create(Guid.NewGuid(), DateTime.UtcNow, DateTime.UtcNow.AddDays(1));
        var store = new SessionStore { Sessions = [current, other, stranger] };
        var service = CreateService(owner, current.Id, store);

        Assert.True((await service.RevokeSessionAsync(stranger.Id)).IsFailure);
        Assert.True((await service.RevokeOtherSessionsAsync()).IsSuccess);
        Assert.Contains(current, store.Sessions);
        Assert.DoesNotContain(other, store.Sessions);
        Assert.Contains(stranger, store.Sessions);
    }

    [Fact]
    public async Task MissingSidCannotManageSessions()
    {
        var service = CreateService(Guid.NewGuid(), null, new SessionStore());
        Assert.True((await service.GetSessionsAsync()).IsFailure);
        Assert.True((await service.RevokeOtherSessionsAsync()).IsFailure);
    }

    private static AuthService CreateService(Guid userId, Guid? sessionId, SessionStore store) =>
        new(null!, null!, Options.Create(new JwtSettings()), new CurrentUser(userId.ToString(), sessionId), store);

    private sealed record CurrentUser(string? UserId, Guid? SessionId) : ICurrentUserService
    {
        public bool IsAuthenticated => UserId is not null;
    }

    private sealed class SessionStore : IRefreshSessionStore
    {
        public List<AuthSession> Sessions { get; init; } = [];
        public Task<IReadOnlyList<AuthSession>> GetActiveAsync(Guid userId, DateTime now, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AuthSession>>(Sessions.Where(x => x.UserId.Value == userId && x.RevokedAt is null && x.ExpiresAt > now).ToList());
        public Task<bool> RevokeOwnedAsync(Guid userId, Guid sessionId, DateTime now, CancellationToken ct)
        {
            var match = Sessions.SingleOrDefault(x => x.Id == sessionId && x.UserId.Value == userId);
            if (match is null) return Task.FromResult(false);
            Sessions.Remove(match);
            return Task.FromResult(true);
        }
        public Task<bool> RevokeOthersAsync(Guid userId, Guid currentSessionId, DateTime now, CancellationToken ct)
        {
            if (!Sessions.Any(x => x.Id == currentSessionId && x.UserId.Value == userId)) return Task.FromResult(false);
            Sessions.RemoveAll(x => x.UserId.Value == userId && x.Id != currentSessionId);
            return Task.FromResult(true);
        }
        public Task<Guid> CreateAsync(Guid userId, string tokenHash, DateTime now, DateTime absoluteExpiry, DateTime tokenExpiry, CancellationToken ct, string? userAgent = null) => throw new NotSupportedException();
        public Task<(Guid UserId, Guid SessionId)?> RotateAsync(string oldHash, string newHash, DateTime now, TimeSpan tokenLifetime, CancellationToken ct) => throw new NotSupportedException();
        public Task<DateTime> GetSessionExpiryAsync(string tokenHash, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsActiveAsync(Guid sessionId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task RevokeAsync(string tokenHash, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task RevokeAllAsync(Guid userId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
    }
}
