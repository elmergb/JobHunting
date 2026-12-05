using JobHunting.Application.Services.Interface;
using JobHunting.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobHunting.Infrastructure.Persistence.Repositories;

public sealed class RefreshSessionStore : IRefreshSessionStore
{
    private readonly AppDbContext _db;
    public RefreshSessionStore(AppDbContext db) => _db = db;

    public async Task<Guid> CreateAsync(Guid userId, string tokenHash, DateTime now, DateTime absoluteExpiry, DateTime tokenExpiry, CancellationToken ct)
    {
        var session = AuthSession.Create(userId, now, absoluteExpiry);
        _db.AuthSessions.Add(session);
        _db.RefreshTokens.Add(RefreshToken.Create(session.Id, tokenHash, now, tokenExpiry));
        await _db.SaveChangesAsync(ct);
        return session.Id;
    }

    public async Task<(Guid UserId, Guid SessionId)?> RotateAsync(string oldHash, string newHash, DateTime now, TimeSpan tokenLifetime, CancellationToken ct)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        var old = await _db.RefreshTokens.AsNoTracking().Include(x => x.Session)
            .SingleOrDefaultAsync(x => x.TokenHash == oldHash, ct);
        if (old is null) return null;

        if (old.ConsumedAt is not null)
        {
            await RevokeSessionAsync(old.SessionId, now, ct);
            await transaction.CommitAsync(ct);
            return null;
        }
        if (old.RevokedAt is not null || old.ExpiresAt <= now || old.Session.RevokedAt is not null || old.Session.ExpiresAt <= now)
            return null;

        var successor = RefreshToken.Create(old.SessionId, newHash, now,
            now + tokenLifetime < old.Session.ExpiresAt ? now + tokenLifetime : old.Session.ExpiresAt);
        var updated = await _db.RefreshTokens
            .Where(x => x.Id == old.Id && x.ConsumedAt == null && x.RevokedAt == null && x.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.ConsumedAt, now)
                .SetProperty(x => x.ReplacedByTokenId, successor.Id), ct);
        if (updated != 1)
        {
            await RevokeSessionAsync(old.SessionId, now, ct);
            await transaction.CommitAsync(ct);
            return null;
        }
        _db.RefreshTokens.Add(successor);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (old.Session.UserId.Value, old.SessionId);
    }

    public async Task RevokeAsync(string tokenHash, DateTime now, CancellationToken ct)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        var sessionId = await _db.RefreshTokens.Where(x => x.TokenHash == tokenHash)
            .Select(x => (Guid?)x.SessionId).SingleOrDefaultAsync(ct);
        if (sessionId is not null) await RevokeSessionAsync(sessionId.Value, now, ct);
        await transaction.CommitAsync(ct);
    }

    // Participates in the caller's DbContext transaction; does not commit independently.
    public async Task RevokeAllAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        var typedUserId = new JobHunting.Domain.Primatives.UserId(userId);
        var sessionIds = _db.AuthSessions.Where(x => x.UserId == typedUserId).Select(x => x.Id);
        await _db.AuthSessions.Where(x => x.UserId == typedUserId && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), ct);
        await _db.RefreshTokens.Where(x => sessionIds.Contains(x.SessionId) && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), ct);
    }

    public async Task<DateTime> GetSessionExpiryAsync(string tokenHash, CancellationToken ct) =>
        await _db.RefreshTokens.Where(x => x.TokenHash == tokenHash).Select(x => x.ExpiresAt).SingleAsync(ct);

    public Task<bool> IsActiveAsync(Guid sessionId, DateTime now, CancellationToken ct) =>
        _db.AuthSessions.AnyAsync(x => x.Id == sessionId && x.RevokedAt == null && x.ExpiresAt > now, ct);

    private async Task RevokeSessionAsync(Guid sessionId, DateTime now, CancellationToken ct)
    {
        await _db.AuthSessions.Where(x => x.Id == sessionId && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), ct);
        await _db.RefreshTokens.Where(x => x.SessionId == sessionId && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), ct);
    }
}
