using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;

namespace JobHunting.Domain.Entities;

public sealed class UserCareerPreference : Entity<CareerPreferenceId>
{
    private UserCareerPreference() { }
    public UserId UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;
    public OnboardingStatus Status { get; private set; }
    public string? Course { get; private set; }
    public ExperienceLevel? ExperienceLevel { get; private set; }
    public IReadOnlyList<CareerGoal> CareerGoals { get; private set; } = Array.Empty<CareerGoal>();
    public IReadOnlyList<string> Industries { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> Roles { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<EmploymentType> EmploymentTypes { get; private set; } = Array.Empty<EmploymentType>();
    public IReadOnlyList<WorkType> WorkArrangements { get; private set; } = Array.Empty<WorkType>();
    public IReadOnlyList<string> Locations { get; private set; } = Array.Empty<string>();
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public DateTime? SkippedAt { get; private set; }

    public static UserCareerPreference Pending(UserId userId, DateTime now) => 
        Create(userId, OnboardingStatus.Pending, now);
    public static UserCareerPreference SkippedForExistingUser(UserId userId, DateTime now) => Create(userId, OnboardingStatus.Skipped, now);

    private static UserCareerPreference Create(UserId userId, OnboardingStatus status, DateTime now)
    {
        RequireUtc(now);
        if (userId is null || userId.Value == Guid.Empty) throw new DomainException("User is required");
        return new UserCareerPreference { Id = CareerPreferenceId.New(), 
            UserId = userId, 
            Status = status,
            CreatedAt = now, 
            UpdatedAt = now, 
            SkippedAt = status == OnboardingStatus.Skipped ? now : null 
        };
    }

    public void Update(string? course, ExperienceLevel? experienceLevel, IReadOnlyList<CareerGoal>? goals,
        IReadOnlyList<string>? industries, IReadOnlyList<string>? roles, IReadOnlyList<EmploymentType>? employmentTypes,
        IReadOnlyList<WorkType>? workArrangements, IReadOnlyList<string>? locations, DateTime now)
    {
        RequireUtc(now);
        if (course is not null && (string.IsNullOrWhiteSpace(course) || course.Trim().Length > 120 ||
            course.Any(char.IsControl)))
            throw new DomainException("Course must be 1 to 120 characters");
        if (experienceLevel is { } level && !Enum.IsDefined(level)) throw new DomainException("Invalid experience level");

        var checkedGoals = ValidateEnums(goals, 8, "career goals");
        var checkedIndustries = ValidateStrings(industries, "industries");
        var checkedRoles = ValidateStrings(roles, "roles");
        var checkedEmploymentTypes = ValidateEnums(employmentTypes, 8, "employment types", value => value != EmploymentType.Unspecified);
        var checkedArrangements = ValidateEnums(workArrangements, 3, "work arrangements");
        var checkedLocations = ValidateStrings(locations, "locations");

        CareerGoals = checkedGoals;
        Industries = checkedIndustries;
        Roles = checkedRoles;
        EmploymentTypes = checkedEmploymentTypes;
        WorkArrangements = checkedArrangements;
        Locations = checkedLocations;
        Course = course?.Trim();
        ExperienceLevel = experienceLevel;
        UpdatedAt = now;
    }

    public void Complete(DateTime now)
    {
        RequireUtc(now);
        if (Status == OnboardingStatus.Completed) return;
        if (Status == OnboardingStatus.Skipped) throw new DomainException("Skipped onboarding cannot be completed");
        Status = OnboardingStatus.Completed;
        CompletedAt = now;
        UpdatedAt = now;
    }

    public void Skip(DateTime now)
    {
        RequireUtc(now);
        if (Status == OnboardingStatus.Skipped) return;
        if (Status == OnboardingStatus.Completed) throw new DomainException("Completed onboarding cannot be skipped");
        Status = OnboardingStatus.Skipped;
        SkippedAt = now;
        UpdatedAt = now;
    }

    private static IReadOnlyList<T> ValidateEnums<T>(IReadOnlyList<T>? items, int max, string label,
        Func<T, bool>? extra = null) where T : struct, Enum
    {
        items ??= [];
        if (items.Count > max || items.Any(value => !Enum.IsDefined(value) || extra is not null && !extra(value)) ||
            items.Distinct().Count() != items.Count) throw new DomainException($"Invalid or duplicate {label}");
        return Array.AsReadOnly(items.ToArray());
    }

    private static IReadOnlyList<string> ValidateStrings(IReadOnlyList<string>? items, string label)
    {
        items ??= [];
        if (items.Count > 8 || items.Any(value => string.IsNullOrWhiteSpace(value) || value.Trim().Length > 120 ||
            value.Any(char.IsControl))) throw new DomainException($"Invalid {label}");
        var normalized = items.Select(value => value.Trim()).ToArray();
        if (normalized.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Length)
            throw new DomainException($"Duplicate {label}");
        return Array.AsReadOnly(normalized);
    }

    private static void RequireUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc) throw new DomainException("Preference timestamps must be UTC");
    }
}
