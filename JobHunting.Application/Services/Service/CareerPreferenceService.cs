using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;

namespace JobHunting.Application.Services.Service;

public sealed class CareerPreferenceService(ICurrentUserService currentUser,
    IUserCareerPreferenceRepository preferences, IUnitOfWork unitOfWork) : ICareerPreferenceService
{
    public async Task<Result<CareerPreferencesResponse>> GetAsync(CancellationToken ct = default)
    {
        var loaded = await LoadAsync(ct);
        return loaded.IsFailure ? Result<CareerPreferencesResponse>.Failure(loaded.Error!)
            : Result<CareerPreferencesResponse>.Success(Map(loaded.Value!));
    }

    public async Task<Result<CareerPreferencesResponse>> UpdateAsync(SaveCareerPreferencesRequest request, CancellationToken ct = default)
    {
        var loaded = await LoadAsync(ct);
        if (loaded.IsFailure) return Result<CareerPreferencesResponse>.Failure(loaded.Error!);
        try { Apply(loaded.Value!, request); }
        catch (DomainException ex) { return Result<CareerPreferencesResponse>.Failure(Error.Invalid(ex.Message)); }
        await unitOfWork.SaveChangesAsync(ct);
        return Result<CareerPreferencesResponse>.Success(Map(loaded.Value!));
    }

    public async Task<Result<CareerPreferencesResponse>> CompleteAsync(SaveCareerPreferencesRequest request, CancellationToken ct = default)
    {
        var loaded = await LoadAsync(ct);
        if (loaded.IsFailure) return Result<CareerPreferencesResponse>.Failure(loaded.Error!);
        var preference = loaded.Value!;
        if (preference.Status == OnboardingStatus.Completed) return Result<CareerPreferencesResponse>.Success(Map(preference));
        if (preference.Status == OnboardingStatus.Skipped)
            return Result<CareerPreferencesResponse>.Failure(Error.Conflict("Onboarding was already skipped"));
        try
        {
            var response = await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                Apply(preference, request);
                preference.Complete(DateTime.UtcNow);
                await unitOfWork.SaveChangesAsync(ct);
                return Map(preference);
            }, ct);
            return Result<CareerPreferencesResponse>.Success(response);
        }
        catch (DomainException ex) { return Result<CareerPreferencesResponse>.Failure(Error.Invalid(ex.Message)); }
    }

    public async Task<Result<CareerPreferencesResponse>> SkipAsync(CancellationToken ct = default)
    {
        var loaded = await LoadAsync(ct);
        if (loaded.IsFailure) return Result<CareerPreferencesResponse>.Failure(loaded.Error!);
        var preference = loaded.Value!;
        if (preference.Status == OnboardingStatus.Skipped) return Result<CareerPreferencesResponse>.Success(Map(preference));
        if (preference.Status == OnboardingStatus.Completed)
            return Result<CareerPreferencesResponse>.Failure(Error.Conflict("Onboarding was already completed"));
        preference.Skip(DateTime.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<CareerPreferencesResponse>.Success(Map(preference));
    }

    private async Task<Result<UserCareerPreference>> LoadAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId))
            return Result<UserCareerPreference>.Failure(Error.Unauthorized("Not authenticated"));
        var preference = await preferences.GetByUserIdAsync(new UserId(userId), ct);
        return preference is null ? Result<UserCareerPreference>.Failure(Error.NotFound("Career preferences not found"))
            : Result<UserCareerPreference>.Success(preference);
    }

    private static void Apply(UserCareerPreference preference, SaveCareerPreferencesRequest request)
    {
        if (request is null) throw new DomainException("Career preferences are required");
        preference.Update(request.Course, request.ExperienceLevel, request.CareerGoals,
            request.Industries, request.Roles, request.EmploymentTypes, request.WorkArrangements,
            request.Locations, DateTime.UtcNow);
    }

    private static CareerPreferencesResponse Map(UserCareerPreference value) => new(value.Status, value.Course,
        value.ExperienceLevel, value.CareerGoals, value.Industries, value.Roles, value.EmploymentTypes,
        value.WorkArrangements, value.Locations, value.CreatedAt, value.UpdatedAt, value.CompletedAt, value.SkippedAt);
}
