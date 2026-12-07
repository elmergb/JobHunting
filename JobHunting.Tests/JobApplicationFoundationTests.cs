using System.Reflection;
using System.Text.Json;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;
using JobHunting.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Tests;

public class JobApplicationFoundationTests
{
    [Fact]
    public async Task ExistingCompanyDoesNotReplaceApplicationWorkplace()
    {
        var company = Company.Create("Existing Company", new Location("Manila"));
        var fixture = new Fixture(company);
        var request = Request("Wishlist", new Location("Cebu"), EmploymentType.Internship,
            companyLocation: new Location("Davao"));

        var result = await fixture.Service.CreateAsync(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(EmploymentType.Internship, result.Value!.EmploymentType);
        Assert.Equal("Cebu", result.Value.Location!.City);
        Assert.Equal("Manila", result.Value.CompanyLocation);
        Assert.Equal("Manila", company.Location!.City);
        Assert.Null(result.Value.AppliedDate);
        Assert.Empty(fixture.Applications.Application!.History);
        Assert.Equal(company.Id, fixture.Applications.Application.CompanyId);
    }

    [Fact]
    public async Task AppliedRemoteInternshipKeepsActualDateAndCalendarEntry()
    {
        var fixture = new Fixture(Company.Create("Existing Company"));
        var appliedDate = DateTime.UtcNow.Date.AddDays(-2).AddHours(12);
        var request = Request("Applied", new Location(null, isRemote: true), EmploymentType.Internship,
            appliedDate: appliedDate);

        var result = await fixture.Service.CreateAsync(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value!.Location!.City);
        Assert.True(result.Value.Location.IsRemote);
        Assert.Equal(appliedDate, result.Value.AppliedDate);
        Assert.Single(fixture.Applications.Application!.History);
        var calendar = new CalendarService(fixture.Calendar, fixture.ApplicationRepository,
            fixture.CompanyRepository, new TestCurrentUser("owner"), null!);
        var entries = await calendar.ListAsync(appliedDate.Date.AddDays(-1), appliedDate.Date.AddDays(2),
            null, null, null, default);
        Assert.True(entries.IsSuccess);
        Assert.Equal(appliedDate.Date, Assert.Single(entries.Value!).StartAt);
    }

    [Fact]
    public async Task InvalidEmploymentTypeAndWishlistDateAreRejectedBeforeSaving()
    {
        var fixture = new Fixture(Company.Create("Existing Company"));

        Assert.True((await fixture.Service.CreateAsync(Request("Wishlist", null, (EmploymentType)999))).IsFailure);
        Assert.True((await fixture.Service.CreateAsync(Request("Wishlist", null, null,
            appliedDate: DateTime.UtcNow))).IsFailure);
        Assert.Null(fixture.Applications.Application);
    }

    [Fact]
    public async Task EmploymentTypeAndRemoteLocationCanBeUpdatedWithoutChangingCompany()
    {
        var company = Company.Create("Existing Company", new Location("Manila"));
        var fixture = new Fixture(company);
        var created = await fixture.Service.CreateAsync(Request("Wishlist", null, null));
        Assert.True(created.IsSuccess);
        Assert.Null(created.Value!.EmploymentType);

        var result = await fixture.Service.UpdateAsync(created.Value.Id,
            new UpdateJobApplicationRequest(Location: new Location(null, isRemote: true),
                EmploymentType: EmploymentType.Freelance));

        Assert.True(result.IsSuccess);
        Assert.Equal(EmploymentType.Freelance, result.Value!.EmploymentType);
        Assert.True(result.Value.Location!.IsRemote);
        Assert.Null(result.Value.AppliedDate);
        Assert.Equal("Manila", company.Location!.City);
        Assert.Equal(company.Id, fixture.Applications.Application!.CompanyId);
        Assert.Empty(fixture.Applications.Application.History);
        var invalid = await fixture.Service.UpdateAsync(created.Value.Id,
            new UpdateJobApplicationRequest(EmploymentType: (EmploymentType)999));
        Assert.True(invalid.IsFailure);
        Assert.Equal(EmploymentType.Freelance, fixture.Applications.Application.EmploymentType);
        var contradictory = await fixture.Service.UpdateAsync(created.Value.Id,
            new UpdateJobApplicationRequest(EmploymentType: EmploymentType.Internship, ClearEmploymentType: true));
        Assert.True(contradictory.IsFailure);
        Assert.Equal(EmploymentType.Freelance, fixture.Applications.Application.EmploymentType);
        var cleared = await fixture.Service.UpdateAsync(created.Value.Id,
            new UpdateJobApplicationRequest(ClearEmploymentType: true));
        Assert.True(cleared.IsSuccess);
        Assert.Null(cleared.Value!.EmploymentType);
    }

    [Fact]
    public void RemoteLocationCanDeserializeWithoutCityButPhysicalLocationRequiresOne()
    {
        var remote = JsonSerializer.Deserialize<Location>("{\"isRemote\":true}",
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.True(remote!.IsRemote);
        Assert.Equal(string.Empty, remote.City);
        Assert.Throws<DomainException>(() => new Location(null));
    }

    [Fact]
    public void EmploymentTypeColumnIsNullableForExistingApplications()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=JobHuntingModelOnly;TrustServerCertificate=True")
            .Options;
        using var db = new AppDbContext(options);
        var column = db.Model.FindEntityType(typeof(JobApplication))!.FindProperty(nameof(JobApplication.EmploymentType));
        Assert.NotNull(column);
        Assert.True(column.IsNullable);
    }

    [SqlServerFact]
    public async Task MigrationPreservesExistingApplicationAndAllowsEmploymentTypeUpdate()
    {
        var template = Environment.GetEnvironmentVariable("JOBHUNTING_TEST_SQL_CONNECTION_TEMPLATE")!;
        var database = $"JobHuntingApplicationFoundation_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(template.Replace("{database}", database, StringComparison.Ordinal)).Options;
        await using var db = new AppDbContext(options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261206153155_AddUserCareerPreferences");
            var company = Company.Create("Existing Company");
            db.Companies.Add(company);
            await db.SaveChangesAsync();
            var id = Guid.NewGuid();
            var appliedDate = DateTime.UtcNow.Date.AddDays(-2);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO JobApplications (Id, UserId, CompanyId, JobTitle, AppliedDate, SourceType, WorkType, Status, IsArchived, CreatedAt) VALUES ({id}, {"owner"}, {company.Id.Value}, {"Developer"}, {appliedDate}, {4}, {0}, {1}, {false}, {DateTime.UtcNow})");

            await migrator.MigrateAsync();
            db.ChangeTracker.Clear();
            var application = await db.JobApplications.SingleAsync(x => x.Id == new ApplicationId(id));
            Assert.Null(application.EmploymentType);
            Assert.Equal(appliedDate, application.AppliedDate);
            application.SetEmploymentType(EmploymentType.Internship);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            Assert.Equal(EmploymentType.Internship,
                (await db.JobApplications.SingleAsync(x => x.Id == new ApplicationId(id))).EmploymentType);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static CreateJobApplicationRequest Request(string status, Location? location,
        EmploymentType? employmentType, DateTime? appliedDate = null, Location? companyLocation = null) => new()
    {
        Company = new CompanyRequest { Name = "Existing Company", Location = companyLocation },
        Application = new CreateApplicationRequest("Developer", null, null, null,
            "JobBoard", null, null, "Remote", AppliedDate: appliedDate, Status: status,
            EmploymentType: employmentType, Location: location)
    };

    private sealed class Fixture
    {
        public IJobApplicationRepository ApplicationRepository { get; }
        public ICompanyRepository CompanyRepository { get; }
        public ICalendarRepository Calendar { get; }
        public ApplicationProxy Applications { get; }
        public JobApplicationService Service { get; }

        public Fixture(Company company)
        {
            ApplicationRepository = DispatchProxy.Create<IJobApplicationRepository, ApplicationProxy>();
            Applications = (ApplicationProxy)ApplicationRepository;
            CompanyRepository = DispatchProxy.Create<ICompanyRepository, CompanyProxy>();
            ((CompanyProxy)CompanyRepository).Company = company;
            Calendar = DispatchProxy.Create<ICalendarRepository, CalendarProxy>();
            ((CalendarProxy)Calendar).Applications = Applications;
            Service = new JobApplicationService(ApplicationRepository, CompanyRepository, null!, new TestUnitOfWork(),
                NullLogger<JobApplicationService>.Instance, new TestCurrentUser("owner"), null!);
        }
    }

    private sealed record TestCurrentUser(string? UserId) : ICurrentUserService
    {
        public bool IsAuthenticated => UserId is not null;
    }

    private sealed class TestUnitOfWork : IUnitOfWork
    {
        public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default) => action();
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(1);
    }

    public class ApplicationProxy : DispatchProxy
    {
        public JobApplication? Application { get; set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(IJobApplicationRepository.AddAsync) => Save((JobApplication)args![0]!),
            nameof(IJobApplicationRepository.GetByIdAsync) => Task.FromResult(Application),
            nameof(IJobApplicationRepository.UpdateAsync) => Task.CompletedTask,
            _ => throw new NotSupportedException(method?.Name)
        };
        private Task Save(JobApplication application)
        {
            Application = application;
            return Task.CompletedTask;
        }
    }

    public class CompanyProxy : DispatchProxy
    {
        public Company Company { get; set; } = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(ICompanyRepository.GetOrCreateByNameAsync) => Task.FromResult(Company),
            nameof(ICompanyRepository.GetByIdAsync) => Task.FromResult<Company?>(Company),
            _ => throw new NotSupportedException(method?.Name)
        };
    }

    public class CalendarProxy : DispatchProxy
    {
        public ApplicationProxy Applications { get; set; } = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(ICalendarRepository.GetApplicationsAsync) =>
                Task.FromResult<IReadOnlyList<JobApplication>>(Applications.Application is { } app ? [app] : []),
            nameof(ICalendarRepository.GetEventsAsync) => Task.FromResult<IReadOnlyList<CalendarEvent>>([]),
            _ => throw new NotSupportedException(method?.Name)
        };
    }
}
