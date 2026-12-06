using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.ValueObjects;

namespace JobHunting.Domain.Entities;

public sealed class JobPosting : Entity<JobPostingId>
{
    private JobPosting() { }
    public CompanyId CompanyId { get; private set; } = null!;
    public Company Company { get; private set; } = null!;
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public EmploymentType EmploymentType { get; private set; }
    public WorkType WorkType { get; private set; }
    public string? Industry { get; private set; }
    public string? Category { get; private set; }
    public string? City { get; private set; }
    public string? State { get; private set; }
    public string? Country { get; private set; }
    public CompensationRange Compensation { get; private set; } = CompensationRange.Undisclosed();
    public int? InternshipDurationWeeks { get; private set; }
    public string? EligibilityRequirements { get; private set; }
    public PostingAvailability Availability { get; private set; }
    public DateTime PublishedAt { get; private set; }
    public DateTime? ClosingAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public string? ApplicationUrl { get; private set; }
    public string? ProviderKey { get; private set; }
    public string? ExternalPostingId { get; private set; }
    public string? CanonicalUrl { get; private set; }
    public DateTime? LastSeenAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public bool IsAvailable(DateTime now) => 
        Availability == PostingAvailability.Published && PublishedAt <= now &&
        (ClosingAt is null || ClosingAt > now) && (ExpiresAt is null || ExpiresAt > now);

    public static JobPosting Create(CompanyId companyId, string title, string description,
        EmploymentType employmentType, WorkType workType, DateTime publishedAt,
        CompensationRange? compensation = null, string? industry = null, string? category = null,
        string? city = null, string? state = null, string? country = null,
        int? internshipDurationWeeks = null, string? eligibilityRequirements = null,
        DateTime? closingAt = null, DateTime? expiresAt = null, string? applicationUrl = null,
        string? providerKey = null, string? externalPostingId = null, string? canonicalUrl = null,
        DateTime? lastSeenAt = null)
    {

        if (companyId is null || companyId.Value == Guid.Empty) 
            throw new DomainException("Company is required");

        if (string.IsNullOrWhiteSpace(title)) 
            throw new DomainException("Posting title is required");

        if (title.Trim().Length > 200) 
            throw new DomainException("Posting title is too long");

        if (string.IsNullOrWhiteSpace(description)) 
            throw new DomainException("Posting description is required");

        if (industry?.Trim().Length > 100 || category?.Trim().Length > 100 ||
            city?.Trim().Length > 120 || state?.Trim().Length > 120 || country?.Trim().Length > 120 ||
            eligibilityRequirements?.Trim().Length > 2000 || applicationUrl?.Trim().Length > 2048 ||
            canonicalUrl?.Trim().Length > 2048 || providerKey?.Trim().Length > 100 || externalPostingId?.Trim().Length > 450)
            throw new DomainException("Posting field is too long");

        if (!Enum.IsDefined(employmentType) || !Enum.IsDefined(workType)) 
            throw new DomainException("Invalid posting type");

        if (publishedAt.Kind != DateTimeKind.Utc || closingAt is { Kind: not DateTimeKind.Utc } ||
            expiresAt is { Kind: not DateTimeKind.Utc } || lastSeenAt is { Kind: not DateTimeKind.Utc })
            throw new DomainException("Posting timestamps must be UTC");

        if (closingAt <= publishedAt || expiresAt <= publishedAt) 
            throw new DomainException("Closing and expiry must follow publication");

        if (internshipDurationWeeks is <= 0 || internshipDurationWeeks is > 260)
            throw new DomainException("Invalid internship duration");

        if (employmentType != EmploymentType.Internship && (internshipDurationWeeks is not null || !string.IsNullOrWhiteSpace(eligibilityRequirements)))
            throw new DomainException("Internship details require an internship posting");

        if ((providerKey is null) != (externalPostingId is null))
            throw new DomainException("Provider and external ID must be supplied together");

        if (providerKey is not null && (string.IsNullOrWhiteSpace(providerKey) || string.IsNullOrWhiteSpace(externalPostingId)))
            throw new DomainException("Provider and external ID cannot be blank");

        static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        return new JobPosting { Id = JobPostingId.New(), CompanyId = companyId, Title = title.Trim(),
            Description = description.Trim(), EmploymentType = employmentType, WorkType = workType,
            PublishedAt = publishedAt, ClosingAt = closingAt, ExpiresAt = expiresAt,
            Industry = Optional(industry), Category = Optional(category), City = Optional(city),
            State = Optional(state), Country = Optional(country), Compensation = compensation ?? CompensationRange.Undisclosed(),
            InternshipDurationWeeks = internshipDurationWeeks, EligibilityRequirements = Optional(eligibilityRequirements),
            ApplicationUrl = Optional(applicationUrl), ProviderKey = Optional(providerKey)?.ToUpperInvariant(),
            ExternalPostingId = Optional(externalPostingId), CanonicalUrl = Optional(canonicalUrl), LastSeenAt = lastSeenAt,
            Availability = PostingAvailability.Published, CreatedAt = DateTime.UtcNow };
    }

    public void Close() => Availability = PostingAvailability.Closed;
}
