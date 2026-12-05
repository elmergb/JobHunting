namespace JobHunting.Domain.Entities;

public sealed class RefreshToken
{
    private RefreshToken() { }
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public AuthSession Session { get; private set; } = null!;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? ConsumedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public Guid? ReplacedByTokenId { get; private set; }

    public static RefreshToken Create(Guid sessionId, string hash, DateTime now, DateTime expiresAt) => new()
    {
        Id = Guid.NewGuid(), SessionId = sessionId, TokenHash = hash, CreatedAt = now, ExpiresAt = expiresAt
    };
}
