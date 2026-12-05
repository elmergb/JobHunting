namespace JobHunting.Application.Services.Interface;

public interface IRefreshSessionStore
{
    Task<Guid> CreateAsync(Guid userId, string tokenHash, DateTime now, DateTime absoluteExpiry, DateTime tokenExpiry, CancellationToken ct);
    Task<(Guid UserId, Guid SessionId)?> RotateAsync(string oldHash, string newHash, DateTime now, TimeSpan tokenLifetime, CancellationToken ct);
    Task<DateTime> GetSessionExpiryAsync(string tokenHash, CancellationToken ct);
    Task<bool> IsActiveAsync(Guid sessionId, DateTime now, CancellationToken ct);
    Task RevokeAsync(string tokenHash, DateTime now, CancellationToken ct);
    Task RevokeAllAsync(Guid userId, DateTime now, CancellationToken ct);
}
