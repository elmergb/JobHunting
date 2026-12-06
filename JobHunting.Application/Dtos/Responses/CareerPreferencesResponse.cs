using JobHunting.Domain;

namespace JobHunting.Application.Dtos.Responses;

public sealed record CareerPreferencesResponse(OnboardingStatus Status, string? Course,
    ExperienceLevel? ExperienceLevel, IReadOnlyList<CareerGoal> CareerGoals,
    IReadOnlyList<string> Industries, IReadOnlyList<string> Roles,
    IReadOnlyList<EmploymentType> EmploymentTypes, IReadOnlyList<WorkType> WorkArrangements,
    IReadOnlyList<string> Locations, DateTime CreatedAt, DateTime UpdatedAt,
    DateTime? CompletedAt, DateTime? SkippedAt);
