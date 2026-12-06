using JobHunting.Domain;
using JobHunting.Domain.ValueObjects;

namespace JobHunting.Application.Dtos.Responses;

public sealed record JobPostingResponse(Guid Id, Guid CompanyId, string CompanyName, string Title,
    string Description, EmploymentType EmploymentType, WorkType WorkType, string? Industry, string? Category,
    string? City, string? State, string? Country, CompensationRange Compensation,
    int? InternshipDurationWeeks, string? EligibilityRequirements, PostingAvailability Availability,
    bool IsAvailable, DateTime PublishedAt, DateTime? ClosingAt, DateTime? ExpiresAt,
    string? ApplicationUrl, string? ProviderKey, string? ExternalPostingId, string? CanonicalUrl, DateTime? LastSeenAt);

public sealed record JobPostingPage(IReadOnlyList<JobPostingResponse> Items, int Page, int PageSize, int TotalCount);
