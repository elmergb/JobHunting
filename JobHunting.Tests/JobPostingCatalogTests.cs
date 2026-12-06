using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Service;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;
using JobHunting.Infrastructure.Persistence;
using JobHunting.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JobHunting.Tests;

public sealed class JobPostingCatalogTests
{
    private static JobPosting Create(EmploymentType type = EmploymentType.FullTime, WorkType work = WorkType.Remote,
        DateTime? published = null, DateTime? expires = null, CompensationRange? compensation = null,
        int? weeks = null, string? eligibility = null) =>
        JobPosting.Create(CompanyId.New(), "Engineer", "Build software", type, work,
            published ?? DateTime.UtcNow.AddDays(-1), compensation, internshipDurationWeeks: weeks,
            eligibilityRequirements: eligibility, expiresAt: expires);

    [Fact]
    public void SupportsRemoteInternshipWithoutCityAndAllowance()
    {
        var allowance = CompensationRange.Paid(null, null, null, 5000, "php", CompensationPeriod.Month);
        var posting = Create(EmploymentType.Internship, compensation: allowance, weeks: 12, eligibility: "Students welcome");
        Assert.Null(posting.City);
        Assert.Equal(WorkType.Remote, posting.WorkType);
        Assert.Equal(12, posting.InternshipDurationWeeks);
        Assert.Equal("PHP", posting.Compensation.Currency);
    }

    [Fact]
    public void ValidatesCompensationAndInternshipRules()
    {
        Assert.Throws<DomainException>(() => CompensationRange.Paid(200, 100, null, null, "USD", CompensationPeriod.Month));
        Assert.Throws<DomainException>(() => CompensationRange.Paid(100, null, 200, null, "USD", CompensationPeriod.Month));
        Assert.Throws<DomainException>(() => CompensationRange.Paid(null, null, null, null, "USD", CompensationPeriod.Month));
        Assert.Throws<DomainException>(() => Create(weeks: 12));
        Assert.Equal(CompensationKind.Unpaid, Create(compensation: CompensationRange.Unpaid()).Compensation.Kind);
        Assert.Equal(CompensationKind.Undisclosed, Create().Compensation.Kind);
    }

    [Fact]
    public void ExpiryAndClosureChangeAvailabilityWithoutDeletingPosting()
    {
        var now = DateTime.UtcNow;
        var expired = Create(published: now.AddDays(-2), expires: now.AddDays(-1));
        Assert.False(expired.IsAvailable(now));
        var active = Create(published: now.AddDays(-1));
        Assert.True(active.IsAvailable(now));
        active.Close();
        Assert.False(active.IsAvailable(now));
    }

    [Fact]
    public void SourceDetailsAreOptionalAndNormalizedWhenPresent()
    {
        var withoutSource = Create();
        Assert.Null(withoutSource.ProviderKey);
        Assert.Null(withoutSource.ExternalPostingId);
        var withSource = JobPosting.Create(CompanyId.New(), "Analyst", "Analyze data", EmploymentType.PartTime,
            WorkType.Hybrid, DateTime.UtcNow, providerKey: " provider ", externalPostingId: " 123 ");
        Assert.Equal("PROVIDER", withSource.ProviderKey);
        Assert.Equal("123", withSource.ExternalPostingId);
        Assert.Throws<DomainException>(() => JobPosting.Create(CompanyId.New(), "Analyst", "Analyze data",
            EmploymentType.PartTime, WorkType.Hybrid, DateTime.UtcNow, providerKey: "provider"));
    }

    [Fact]
    public async Task RejectsInvalidSearchPagesBeforeDatabaseAccess()
    {
        var service = new JobPostingService(new EmptyRepository());
        Assert.True((await service.SearchAsync(new JobPostingQuery(Page: 0), default)).IsFailure);
        Assert.True((await service.SearchAsync(new JobPostingQuery(PageSize: 101), default)).IsFailure);
        Assert.True((await service.SearchAsync(new JobPostingQuery(Sort: "unknown"), default)).IsFailure);
        var page = await service.SearchAsync(new JobPostingQuery(Page: 2, PageSize: 10), default);
        Assert.True(page.IsSuccess);
        Assert.Equal(2, page.Value!.Page);
        Assert.Equal(10, page.Value.PageSize);
    }

    private sealed class EmptyRepository : IJobPostingRepository
    {
        public Task AddAsync(JobPosting posting, CancellationToken ct) => throw new NotSupportedException();
        public Task<JobPosting?> GetAsync(JobPostingId id, CancellationToken ct) => Task.FromResult<JobPosting?>(null);
        public Task<(IReadOnlyList<JobPosting> Items, int Total)> SearchAsync(string? keyword, EmploymentType? employmentType,
            string? industry, string? category, string? location, WorkType? workType, bool? available,
            string sort, int page, int pageSize, DateTime now, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<JobPosting>, int)>(([], 0));
    }

    [SqlServerFact]
    public async Task SearchAndUniqueProviderKeyPersistInIsolatedSqlServer()
    {
        var database = $"JobHuntingCatalogTest_{Guid.NewGuid():N}";
        var template = Environment.GetEnvironmentVariable("JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE")!;
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(template.Replace("{database}", database, StringComparison.Ordinal)).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        try
        {
            var company = Company.Create("Catalog Test Company");
            db.Companies.Add(company);
            var now = DateTime.UtcNow;
            var first = JobPosting.Create(company.Id, "Analyst", "Analyze records", EmploymentType.Internship,
                WorkType.Remote, now.AddDays(-2), industry: "Finance", category: "Data", country: "Philippines",
                internshipDurationWeeks: 12, providerKey: "test", externalPostingId: "one");
            var second = JobPosting.Create(company.Id, "Designer", "Design systems", EmploymentType.FullTime,
                WorkType.Hybrid, now.AddDays(-1), industry: "Technology", country: "Philippines",
                expiresAt: now.AddHours(-1), providerKey: "test", externalPostingId: "two");
            db.JobPostings.AddRange(first, second);
            await db.SaveChangesAsync();
            var repository = new JobPostingRepository(db);
            var matching = await repository.SearchAsync("Analyst", EmploymentType.Internship, "Finance", "Data",
                "Philippines", WorkType.Remote, true, "newest", 1, 10, now, default);
            Assert.Single(matching.Items);
            Assert.Equal(first.Id, matching.Items[0].Id);
            var page = await repository.SearchAsync(null, null, null, null, null, null, null,
                "newest", 2, 1, now, default);
            Assert.Equal(2, page.Total);
            Assert.Equal(first.Id, Assert.Single(page.Items).Id);
            var expired = await repository.SearchAsync(null, null, null, null, null, null, false,
                "newest", 1, 10, now, default);
            Assert.Equal(second.Id, Assert.Single(expired.Items).Id);
            db.JobPostings.Add(JobPosting.Create(company.Id, "Duplicate", "Duplicate listing",
                EmploymentType.FullTime, WorkType.Remote, now, providerKey: "TEST", externalPostingId: "one"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
