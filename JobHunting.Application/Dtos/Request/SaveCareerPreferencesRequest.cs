using JobHunting.Domain;

namespace JobHunting.Application.Dtos.Request;

public sealed record SaveCareerPreferencesRequest(
    string? Course = null,
    ExperienceLevel? ExperienceLevel = null,
    IReadOnlyList<CareerGoal>? CareerGoals = null,
    IReadOnlyList<string>? Industries = null,
    IReadOnlyList<string>? Roles = null,
    IReadOnlyList<EmploymentType>? EmploymentTypes = null,
    IReadOnlyList<WorkType>? WorkArrangements = null,
    IReadOnlyList<string>? Locations = null);
