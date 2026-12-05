namespace JobHunting.Application.Services.Interface;

public interface IRefreshSessionStore
{
    Task CreateAsync(Guid userId, string tokenHash, DateTime now, DateTime absoluteExpiry, DateTime tokenExpiry, CancellationToken ct);
    Task<Guid?> RotateAsync(string oldHash, string newHash, DateTime now, TimeSpan tokenLifetime, CancellationToken ct);
    Task<DateTime> GetSessionExpiryAsync(string tokenHash, CancellationToken ct);
    Task RevokeAsync(string tokenHash, DateTime now, CancellationToken ct);
}
