using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Settings;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using UserId = JobHunting.Domain.Primatives.UserId;

namespace JobHunting.Application.Services.Service
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher<User> _passwordHasher;
        private readonly JwtSettings _jwtSettings;
        private readonly ICurrentUserService _currentUser;
        private readonly IRefreshSessionStore _sessions;

        public AuthService(
            IUserRepository userRepository,
            IPasswordHasher<User> passwordHasher,
            IOptions<JwtSettings> jwtSettings,
            ICurrentUserService currentUser,
            IRefreshSessionStore sessions)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _jwtSettings = jwtSettings.Value;
            _currentUser = currentUser;
            _sessions = sessions;
        }

        public async Task<Result<AuthTokens>> LoginAsync(LoginRequest request, string? userAgent = null, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(request.Email))
                return Result<AuthTokens>.Failure(Error.Invalid("Email is required"));

            if (string.IsNullOrWhiteSpace(request.Password))
                return Result<AuthTokens>.Failure(Error.Invalid("Password is required"));

            var user = await _userRepository.GetByEmailAsync(request.Email, ct);

            if (user is null)
                return Result<AuthTokens>.Failure(Error.Unauthorized("Invalid email or password"));

            var verificationResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

            if (verificationResult == PasswordVerificationResult.Failed || !user.IsActive)
                return Result<AuthTokens>.Failure(Error.Unauthorized("Invalid email or password"));

            var now = DateTime.UtcNow;
            var refreshToken = GenerateRefreshToken();
            var absoluteExpiry = now.AddDays(_jwtSettings.SessionLifetimeDays);
            var refreshTokenExpiry = Min(now.AddDays(_jwtSettings.RefreshTokenExpiryDays), absoluteExpiry);

            var sessionId = await _sessions.CreateAsync(user.Id.Value, Hash(refreshToken), now, absoluteExpiry, refreshTokenExpiry, ct, userAgent);
            var accessToken = GenerateAccessToken(user, sessionId);
            var accessTokenExpiry = now.AddMinutes(_jwtSettings.AccessTokenExpiryMinutes);

            return Result<AuthTokens>.Success(new AuthTokens(new LoginResponse(
                UserId: user.Id.Value,
                Email: user.Email,
                FirstName: user.FirstName,
                LastName: user.LastName,
                AccessToken: accessToken,
                AccessTokenExpiry: accessTokenExpiry
            ), refreshToken, refreshTokenExpiry));
        }

        public async Task<Result<AuthTokens>> RefreshAsync(string? refreshToken, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return Result<AuthTokens>.Failure(Error.Unauthorized("Refresh session is unavailable"));

            var nextToken = GenerateRefreshToken();
            var now = DateTime.UtcNow;
            var session = await _sessions.RotateAsync(Hash(refreshToken), Hash(nextToken), now,
                TimeSpan.FromDays(_jwtSettings.RefreshTokenExpiryDays), ct);

            if (session is null)
                return Result<AuthTokens>.Failure(Error.Unauthorized("Refresh session is unavailable"));
            var user = await _userRepository.GetByIdAsync(new UserId(session.Value.UserId), ct);
            if (user is null || !user.IsActive)
            {
                await _sessions.RevokeAsync(Hash(nextToken), now, ct);
                return Result<AuthTokens>.Failure(Error.Unauthorized("Refresh session is unavailable"));
            }
            var access = new LoginResponse(user.Id.Value, user.Email, user.FirstName, user.LastName,
                GenerateAccessToken(user, session.Value.SessionId), now.AddMinutes(_jwtSettings.AccessTokenExpiryMinutes));
            // The store bounds each rotation by the absolute session expiry.
            var expiry = Min(now.AddDays(_jwtSettings.RefreshTokenExpiryDays),
                await _sessions.GetSessionExpiryAsync(Hash(nextToken), ct));
            return Result<AuthTokens>.Success(new AuthTokens(access, nextToken, expiry));
        }

        public Task LogoutAsync(string? refreshToken, CancellationToken ct = default) =>
            string.IsNullOrWhiteSpace(refreshToken) ? Task.CompletedTask : _sessions.RevokeAsync(Hash(refreshToken), DateTime.UtcNow, ct);

        public async Task<Result<IReadOnlyList<AuthSessionResponse>>> GetSessionsAsync(CancellationToken ct = default)
        {
            if (!TryCurrentSession(out var userId, out var sessionId))
                return Result<IReadOnlyList<AuthSessionResponse>>.Failure(Error.Unauthorized("Not authenticated"));
            var sessions = await _sessions.GetActiveAsync(userId, DateTime.UtcNow, ct);
            return Result<IReadOnlyList<AuthSessionResponse>>.Success(sessions.Select(x =>
                new AuthSessionResponse(x.Id, AsUtc(x.CreatedAt), AsUtc(x.ExpiresAt),
                    x.LastActiveAt is { } lastActiveAt ? AsUtc(lastActiveAt) : null,
                    x.UserAgent, x.Id == sessionId)).ToList());
        }

        public async Task<Result> RevokeSessionAsync(Guid sessionId, CancellationToken ct = default)
        {
            if (!TryCurrentSession(out var userId, out _)) return Result.Failure(Error.Unauthorized("Not authenticated"));
            return await _sessions.RevokeOwnedAsync(userId, sessionId, DateTime.UtcNow, ct)
                ? Result.Success() : Result.Failure(Error.NotFound("Session not found"));
        }

        public async Task<Result> RevokeOtherSessionsAsync(CancellationToken ct = default)
        {
            if (!TryCurrentSession(out var userId, out var sessionId)) return Result.Failure(Error.Unauthorized("Not authenticated"));
            return await _sessions.RevokeOthersAsync(userId, sessionId, DateTime.UtcNow, ct)
                ? Result.Success() : Result.Failure(Error.Unauthorized("Session is no longer active"));
        }

        private bool TryCurrentSession(out Guid userId, out Guid sessionId)
        {
            sessionId = _currentUser.SessionId ?? Guid.Empty;
            return Guid.TryParse(_currentUser.UserId, out userId) && sessionId != Guid.Empty;
        }

        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
        private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
        private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));


        public async Task<Result<UserResponse>> GetCurrentUser(CancellationToken ct = default)
        {
            var rawId = _currentUser.UserId;

            if (string.IsNullOrWhiteSpace(rawId))
                return Result<UserResponse>.Failure(Error.Unauthorized("Not authenticated"));

            if (!Guid.TryParse(rawId, out var guid))
                return Result<UserResponse>.Failure(Error.Invalid("Invalid user identifier in token"));

            var currentId = new UserId(guid);

            var user = await _userRepository.GetByIdAsync(currentId, ct);

            if (user is null)
                return Result<UserResponse>.Failure(Error.NotFound("User not found"));

            return Result<UserResponse>.Success(MapToResponse(user));
        }

        private static UserResponse MapToResponse(User user) =>
            new(
                Id: user.Id.Value,
                FirstName: user.FirstName,
                MiddleName: user.MiddleName,
                LastName: user.LastName,
                Email: user.Email,
                CreatedAt: user.CreatedAt
            );

        private string GenerateAccessToken(User user, Guid sessionId)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub,   user.Id.Value.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.GivenName, user.FirstName),
                new Claim(JwtRegisteredClaimNames.FamilyName, user.LastName),
                new Claim(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString()),
                new Claim("sid", sessionId.ToString())
            };

            var token = new JwtSecurityToken(
                issuer:             _jwtSettings.Issuer,
                audience:           _jwtSettings.Audience,
                claims:             claims,
                expires:            DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpiryMinutes),
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private static string GenerateRefreshToken()
        {
            var bytes = RandomNumberGenerator.GetBytes(64);
            return Convert.ToBase64String(bytes);
        }
    }
}
