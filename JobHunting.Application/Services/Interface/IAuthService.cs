using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Application.Services.Interface
{
    public interface IAuthService
    {
        Task<Result<AuthTokens>> LoginAsync(LoginRequest request, string? userAgent = null, CancellationToken ct = default);
        Task<Result<AuthTokens>> RefreshAsync(string? refreshToken, CancellationToken ct = default);
        Task LogoutAsync(string? refreshToken, CancellationToken ct = default);
        Task<Result<UserResponse>> GetCurrentUser(CancellationToken ct = default);
        Task<Result<IReadOnlyList<AuthSessionResponse>>> GetSessionsAsync(CancellationToken ct = default);
        Task<Result> RevokeSessionAsync(Guid sessionId, CancellationToken ct = default);
        Task<Result> RevokeOtherSessionsAsync(CancellationToken ct = default);
    }
}
