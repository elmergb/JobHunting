namespace JobHunting.Domain.Entities;

public sealed class AuthSession
{
    private AuthSession() { }
    public Guid Id { get; private set; }
    public JobHunting.Domain.Primatives.UserId UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public DateTime? LastActiveAt { get; private set; }
    public string? UserAgent { get; private set; }

    public static AuthSession Create(Guid userId, DateTime now, DateTime expiresAt, string? userAgent = null) => new()
    {
        Id = Guid.NewGuid(), UserId = new JobHunting.Domain.Primatives.UserId(userId), CreatedAt = now, ExpiresAt = expiresAt,
        LastActiveAt = now,
        UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : new string(userAgent.Where(c => !char.IsControl(c)).Take(256).ToArray()).Trim()
    };

    public void Revoke(DateTime now) => RevokedAt ??= now;
}
