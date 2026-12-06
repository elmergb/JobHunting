using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Text;
using UserId = JobHunting.Domain.Primatives.UserId;

namespace JobHunting.Application.Services.Service
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher<User> _passwordHasher;
        private readonly ICurrentUserService _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IRefreshSessionStore _sessions;
        private readonly IUserCareerPreferenceRepository _careerPreferences;

        public UserService(IUserRepository userRepository, IPasswordHasher<User> passwordHasher, ICurrentUserService currentUserService, IUnitOfWork unitOfWork, IRefreshSessionStore sessions, IUserCareerPreferenceRepository careerPreferences)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _currentUser = currentUserService;
            _unitOfWork = unitOfWork;
            _sessions = sessions;
            _careerPreferences = careerPreferences;
        }

        public async Task<Result<UserResponse>> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(request.FirstName))
                return Result<UserResponse>.Failure(Error.Invalid("FirstName is required"));

            if (string.IsNullOrWhiteSpace(request.LastName))
                return Result<UserResponse>.Failure(Error.Invalid("LastName is required"));

            if (string.IsNullOrWhiteSpace(request.Email))
                return Result<UserResponse>.Failure(Error.Invalid("Email is required"));

            if (string.IsNullOrWhiteSpace(request.Password))
                return Result<UserResponse>.Failure(Error.Invalid("Password is required"));

            if (request.Password.Length < 8)
                return Result<UserResponse>.Failure(Error.Invalid("Password must be at least 8 characters"));

            var existing = await _userRepository.GetByEmailAsync(request.Email, ct);

            if (existing is not null)
                return Result<UserResponse>.Failure(Error.Conflict("Email is already in use"));

            var passwordHash = _passwordHasher.HashPassword(null!, request.Password);

            var user = User.Create(
                firstName: request.FirstName,
                middleName: request.MiddleName,
                lastName: request.LastName,
                email: request.Email,
                passwordHash: passwordHash
            );

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                // UserRepository currently saves immediately; the transaction keeps both inserts atomic.
                await _userRepository.AddAsync(user, ct);
                await _careerPreferences.AddAsync(UserCareerPreference.Pending(user.Id, DateTime.UtcNow), ct);
                await _unitOfWork.SaveChangesAsync(ct);
                return true;
            }, ct);

            return Result<UserResponse>.Success(MapToResponse(user));
        }

        public async Task<Result<UserResponse>> GetByIdAsync(Guid userId, CancellationToken ct = default)
        {
            var id = new UserId(userId);
            var user = await _userRepository.GetByIdAsync(id, ct);
            if (user is null)
                return Result<UserResponse>.Failure(Error.NotFound("User not found"));

            return Result<UserResponse>.Success(MapToResponse(user));
        }

        public async Task<Result<string>> ChangePasswordAsync(ChangeProfile.ChangePassword password, CancellationToken ct = default)
        {
            if (password is null)
                return Result<string>.Failure(Error.Invalid("Password details are required"));

            if (!Guid.TryParse(_currentUser.UserId, out var parsedId))
                return Result<string>.Failure(Error.Unauthorized("Not authenticated"));

            if (string.IsNullOrWhiteSpace(password.currentPassword) || string.IsNullOrWhiteSpace(password.newPassword) ||
                string.IsNullOrWhiteSpace(password.confirmPassword))
                return Result<string>.Failure(Error.Invalid("All password fields are required"));

            if (password.newPassword.Length < 8)
                return Result<string>.Failure(Error.Invalid("Password must be at least 8 characters"));

            if (password.newPassword != password.confirmPassword)
                return Result<string>.Failure(Error.Invalid("Passwords do not match"));

            var user = await _userRepository.GetByIdAsync(new UserId(parsedId), ct);
            if (user is null)
                return Result<string>.Failure(Error.NotFound("User not found"));

            if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password.currentPassword) == PasswordVerificationResult.Failed)
                return Result<string>.Failure(Error.Invalid("Current password is incorrect"));

            if (password.currentPassword == password.newPassword)
                return Result<string>.Failure(Error.Invalid("New password must be different from the current password"));

            var passwordHash = _passwordHasher.HashPassword(user, password.newPassword);
            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                user.ChangePassword(passwordHash);
                await _unitOfWork.SaveChangesAsync(ct);
                await _sessions.RevokeAllAsync(parsedId, DateTime.UtcNow, ct);
                return true;
            }, ct);

            return Result<string>.Success("Password changed successfully");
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
    }
}
