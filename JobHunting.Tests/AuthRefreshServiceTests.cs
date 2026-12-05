using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.IdentityModel.Tokens.Jwt;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Application.Settings;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace JobHunting.Tests;

public class AuthRefreshServiceTests
{
    [Fact]
    public async Task LoginStoresOnlyHashAndRefreshRotatesToken()
    {
        var (service, store) = CreateService();
        var login = await service.LoginAsync(new LoginRequest("person@example.test", "password123"));
        Assert.True(login.IsSuccess);
        Assert.NotNull(login.Value);
        Assert.NotEqual(login.Value.RefreshToken, store.CreatedHash);
        Assert.Equal(Hash(login.Value.RefreshToken), store.CreatedHash);
        Assert.True(login.Value.RefreshExpiresAt <= DateTime.UtcNow.AddDays(7));
        Assert.Equal(store.SessionId.ToString(), new JwtSecurityTokenHandler()
            .ReadJwtToken(login.Value.Access.AccessToken).Claims.Single(x => x.Type == "sid").Value);

        var refresh = await service.RefreshAsync(login.Value.RefreshToken);
        Assert.True(refresh.IsSuccess);
        Assert.NotEqual(login.Value.RefreshToken, refresh.Value!.RefreshToken);
        Assert.Equal(Hash(login.Value.RefreshToken), store.LastOldHash);
        Assert.Equal(Hash(refresh.Value.RefreshToken), store.LastNewHash);
        Assert.Equal(login.Value.Access.UserId, refresh.Value.Access.UserId);
        Assert.True((await service.RefreshAsync(login.Value.RefreshToken)).IsFailure);
    }

    [Fact]
    public async Task InvalidRefreshIsRejectedAndLogoutRevokesHashedToken()
    {
        var (service, store) = CreateService();
        var invalid = await service.RefreshAsync("not-a-token");
        Assert.True(invalid.IsFailure);

        var login = await service.LoginAsync(new LoginRequest("person@example.test", "password123"));
        await service.LogoutAsync(login.Value!.RefreshToken);
        Assert.Equal(Hash(login.Value.RefreshToken), store.LastRevokedHash);
        Assert.False(await store.IsActiveAsync(store.SessionId, DateTime.UtcNow, CancellationToken.None));
    }

    private static (AuthService Service, SessionStore Store) CreateService()
    {
        var user = User.Create("Test", null, "Person", "person@example.test", "");
        var hasher = new PasswordHasher<User>();
        user.SetPassword(hasher.HashPassword(user, "password123"));
        var repository = DispatchProxy.Create<IUserRepository, UserRepositoryProxy>();
        ((UserRepositoryProxy)repository).User = user;
        var store = new SessionStore { UserId = user.Id.Value };
        var settings = Options.Create(new JwtSettings
        {
            Secret = "test-only-secret-with-enough-characters-for-hmac-sha256",
            Issuer = "Test", Audience = "Test", AccessTokenExpiryMinutes = 60,
            RefreshTokenExpiryDays = 7, SessionLifetimeDays = 30
        });
        return (new AuthService(repository, hasher, settings, new CurrentUserStub(), store), store);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private sealed class CurrentUserStub : ICurrentUserService
    {
        public string? UserId => null;
        public bool IsAuthenticated => false;
    }

    private sealed class SessionStore : IRefreshSessionStore
    {
        public Guid UserId { get; init; }
        public Guid SessionId { get; } = Guid.NewGuid();
        public string? CreatedHash { get; private set; }
        public string? LastOldHash { get; private set; }
        public string? LastNewHash { get; private set; }
        public string? LastRevokedHash { get; private set; }
        private string? _activeHash;
        private DateTime _expiry;

        public Task<Guid> CreateAsync(Guid userId, string tokenHash, DateTime now, DateTime absoluteExpiry, DateTime tokenExpiry, CancellationToken ct, string? userAgent = null)
        {
            CreatedHash = _activeHash = tokenHash;
            _expiry = tokenExpiry;
            return Task.FromResult(SessionId);
        }

        public Task<(Guid UserId, Guid SessionId)?> RotateAsync(string oldHash, string newHash, DateTime now, TimeSpan tokenLifetime, CancellationToken ct)
        {
            LastOldHash = oldHash;
            LastNewHash = newHash;
            if (oldHash != _activeHash || now >= _expiry) return Task.FromResult<(Guid, Guid)?>(null);
            _activeHash = newHash;
            _expiry = now + tokenLifetime;
            return Task.FromResult<(Guid, Guid)?>((UserId, SessionId));
        }

        public Task<DateTime> GetSessionExpiryAsync(string tokenHash, CancellationToken ct) => Task.FromResult(_expiry);
        public Task<bool> IsActiveAsync(Guid sessionId, DateTime now, CancellationToken ct) =>
            Task.FromResult(sessionId == SessionId && _activeHash is not null && now < _expiry);
        public Task RevokeAsync(string tokenHash, DateTime now, CancellationToken ct)
        {
            LastRevokedHash = tokenHash;
            _activeHash = null;
            return Task.CompletedTask;
        }
        public Task RevokeAllAsync(Guid userId, DateTime now, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<AuthSession>> GetActiveAsync(Guid userId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RevokeOwnedAsync(Guid userId, Guid sessionId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RevokeOthersAsync(Guid userId, Guid currentSessionId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
    }

    public class UserRepositoryProxy : DispatchProxy
    {
        public User? User { get; set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(IUserRepository.GetByEmailAsync) => Task.FromResult(User),
            nameof(IUserRepository.GetByIdAsync) => Task.FromResult(User),
            _ => throw new NotSupportedException(method?.Name)
        };
    }
}
