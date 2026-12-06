using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;

namespace JobHunting.Domain.Repositories;

public interface IJobPostingRepository
{
    Task AddAsync(JobPosting posting, CancellationToken ct);
    Task<JobPosting?> GetAsync(JobPostingId id, CancellationToken ct);
    Task<(IReadOnlyList<JobPosting> Items, int Total)> SearchAsync(string? keyword, EmploymentType? employmentType,
        string? industry, string? category, string? location, WorkType? workType, bool? available,
        string sort, int page, int pageSize, DateTime now, CancellationToken ct);
}
