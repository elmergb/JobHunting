namespace JobHunting.Application.Dtos.Responses;

public sealed record AuthSessionResponse(Guid Id, DateTime CreatedAt, DateTime ExpiresAt,
    DateTime? LastActiveAt, string? UserAgent, bool IsCurrent);
