using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;

namespace JobHunting.Application.Services.Service;

public sealed class JobPostingService(IJobPostingRepository postings) : IJobPostingService
{
    public async Task<Result<JobPostingPage>> SearchAsync(JobPostingQuery query, CancellationToken ct)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > 100 || query.Page > int.MaxValue / query.PageSize || query.Keyword?.Length > 200 ||
            query.Industry?.Length > 100 || query.Category?.Length > 100 || query.Location?.Length > 100 ||
            (query.EmploymentType is { } employment && !Enum.IsDefined(employment)) ||
            (query.WorkType is { } work && !Enum.IsDefined(work)) ||
            !new[] { "newest", "oldest", "company", "closing" }.Contains(query.Sort, StringComparer.OrdinalIgnoreCase))
            return Result<JobPostingPage>.Failure(Error.Invalid("Invalid job posting filters or pagination"));
        var now = DateTime.UtcNow;
        var (items, total) = await postings.SearchAsync(query.Keyword?.Trim(), query.EmploymentType,
            query.Industry?.Trim(), query.Category?.Trim(), query.Location?.Trim(), query.WorkType,
            query.Available, query.Sort.ToLowerInvariant(), query.Page, query.PageSize, now, ct);
        return Result<JobPostingPage>.Success(new(items.Select(x => Map(x, now)).ToList(), query.Page, query.PageSize, total));
    }

    public async Task<Result<JobPostingResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        var posting = await postings.GetAsync(new JobPostingId(id), ct);
        return posting is null ? Result<JobPostingResponse>.Failure(Error.NotFound("Posting not found"))
            : Result<JobPostingResponse>.Success(Map(posting, DateTime.UtcNow));
    }

    private static JobPostingResponse Map(JobPosting x, DateTime now) => new(x.Id.Value, x.CompanyId.Value,
        x.Company.Name, x.Title, x.Description, x.EmploymentType, x.WorkType, x.Industry, x.Category,
        x.City, x.State, x.Country, x.Compensation, x.InternshipDurationWeeks, x.EligibilityRequirements,
        x.Availability, x.IsAvailable(now), AsUtc(x.PublishedAt), Utc(x.ClosingAt), Utc(x.ExpiresAt),
        x.ApplicationUrl, x.ProviderKey, x.ExternalPostingId, x.CanonicalUrl, Utc(x.LastSeenAt));

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    private static DateTime? Utc(DateTime? value) => value is { } timestamp ? AsUtc(timestamp) : null;
}
