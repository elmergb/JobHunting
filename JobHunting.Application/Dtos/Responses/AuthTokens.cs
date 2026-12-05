namespace JobHunting.Application.Dtos.Responses;

// The refresh token is used only by the HTTP layer to write an HttpOnly cookie.
public sealed record AuthTokens(LoginResponse Access, string RefreshToken, DateTime RefreshExpiresAt);
