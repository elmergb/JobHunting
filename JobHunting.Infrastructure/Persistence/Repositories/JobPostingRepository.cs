using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JobHunting.Infrastructure.Persistence.Repositories;

public sealed class JobPostingRepository(AppDbContext db) : IJobPostingRepository
{
    public async Task AddAsync(JobPosting posting, CancellationToken ct) =>
        await db.JobPostings.AddAsync(posting, ct);

    public Task<JobPosting?> GetAsync(JobPostingId id, CancellationToken ct) =>
        db.JobPostings.AsNoTracking().Include(x => x.Company).SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task<(IReadOnlyList<JobPosting> Items, int Total)> SearchAsync(string? keyword, EmploymentType? employmentType,
        string? industry, string? category, string? location, WorkType? workType, bool? available,
        string sort, int page, int pageSize, DateTime now, CancellationToken ct)
    {
        var query = db.JobPostings.AsNoTracking().Include(x => x.Company).AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.Title.Contains(keyword) || x.Description.Contains(keyword) || x.Company.Name.Contains(keyword));
        if (employmentType is { } employment) query = query.Where(x => x.EmploymentType == employment);
        if (!string.IsNullOrWhiteSpace(industry)) query = query.Where(x => x.Industry != null && x.Industry.Contains(industry));
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category != null && x.Category.Contains(category));
        if (!string.IsNullOrWhiteSpace(location))
            query = query.Where(x => (x.City != null && x.City.Contains(location)) ||
                (x.State != null && x.State.Contains(location)) || (x.Country != null && x.Country.Contains(location)));
        if (workType is { } arrangement) query = query.Where(x => x.WorkType == arrangement);
        if (available is { } isAvailable)
        {
            if (isAvailable) query = query.Where(x => x.Availability == PostingAvailability.Published &&
                x.PublishedAt <= now && (x.ClosingAt == null || x.ClosingAt > now) && (x.ExpiresAt == null || x.ExpiresAt > now));
            else query = query.Where(x => x.Availability != PostingAvailability.Published ||
                x.PublishedAt > now || (x.ClosingAt != null && x.ClosingAt <= now) || (x.ExpiresAt != null && x.ExpiresAt <= now));
        }
        var total = await query.CountAsync(ct);
        query = sort switch
        {
            "oldest" => query.OrderBy(x => x.PublishedAt).ThenBy(x => x.Id),
            "company" => query.OrderBy(x => x.Company.Name).ThenByDescending(x => x.PublishedAt).ThenBy(x => x.Id),
            "closing" => query.OrderBy(x => x.ClosingAt == null).ThenBy(x => x.ClosingAt).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.PublishedAt).ThenBy(x => x.Id)
        };
        return (await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct), total);
    }
}
