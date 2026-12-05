using System.Reflection;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobHunting.Tests;

public class InterviewOwnershipTests
{
    [Theory]
    [InlineData("other-user", false)]
    [InlineData("owner", true)]
    [InlineData(null, false)]
    public async Task SchedulingRequiresOwnership(string? currentUserId, bool allowed)
    {
        var application = JobApplication.Create("owner", CompanyId.New(), "Developer", null, ApplicationSource.LinkedIn(""));
        var repository = DispatchProxy.Create<IJobApplicationRepository, ApplicationRepositoryProxy>();
        var proxy = (ApplicationRepositoryProxy)repository;
        proxy.Application = application;
        var service = new JobApplicationService(repository, null!, null!, null!,
            NullLogger<JobApplicationService>.Instance, new TestCurrentUser(currentUserId), CreateConflicts());
        var request = new ScheduleInterviewRequest(InterviewType.PhoneScreen, DateTime.UtcNow.AddDays(1), 30, null, null, null);

        var result = await service.ScheduleInterviewAsync(application.Id.Value, request);

        Assert.Equal(allowed, result.IsSuccess);
        Assert.Equal(allowed ? 1 : 0, application.Interviews.Count);
        Assert.Equal(allowed ? 1 : 0, proxy.SaveCount);
        if (!allowed) Assert.Equal("Application not found", result.Error!.Message);
    }

    [Fact]
    public async Task AnotherUserCannotReadChangeOrDeleteAnInterview()
    {
        var application = JobApplication.Create("owner", CompanyId.New(), "Developer", null, ApplicationSource.LinkedIn(""));
        var interview = application.ScheduleInterview(InterviewType.PhoneScreen, DateTime.UtcNow.AddDays(1), TimeSpan.FromMinutes(30));
        var repository = DispatchProxy.Create<IJobApplicationRepository, ApplicationRepositoryProxy>();
        var proxy = (ApplicationRepositoryProxy)repository;
        proxy.Application = application;
        var service = new JobApplicationService(repository, null!, null!, null!,
            NullLogger<JobApplicationService>.Instance, new TestCurrentUser("other-user"), CreateConflicts());

        Assert.True((await service.GetInterviewAsync(application.Id.Value, interview.Id.Value)).IsFailure);
        Assert.True((await service.RescheduleInterviewAsync(application.Id.Value, interview.Id.Value,
            new ScheduleInterviewRequest(InterviewType.Onsite, DateTime.UtcNow.AddDays(2), 45, null, null, null))).IsFailure);
        Assert.True((await service.CancelInterviewAsync(application.Id.Value, interview.Id.Value, "No longer available")).IsFailure);
        Assert.True((await service.DeleteInterviewAsync(application.Id.Value, interview.Id.Value)).IsFailure);
        Assert.Equal(0, proxy.SaveCount);
        Assert.Single(application.Interviews);
        Assert.Equal(InterviewStatus.Scheduled, interview.Status);
    }

    [Theory]
    [InlineData(-1, 30)]
    [InlineData(1, 0)]
    [InlineData(1, 1440)]
    public async Task InvalidInterviewTimeOrDurationIsRejected(int daysFromNow, int durationMinutes)
    {
        var app = JobApplication.Create("owner", CompanyId.New(), "Developer", null, ApplicationSource.LinkedIn(""));
        var repository = DispatchProxy.Create<IJobApplicationRepository, ApplicationRepositoryProxy>();
        var proxy = (ApplicationRepositoryProxy)repository;
        proxy.Application = app;
        var service = new JobApplicationService(repository, null!, null!, null!,
            NullLogger<JobApplicationService>.Instance, new TestCurrentUser("owner"), CreateConflicts());

        var result = await service.ScheduleInterviewAsync(app.Id.Value,
            new ScheduleInterviewRequest(InterviewType.PhoneScreen, DateTime.UtcNow.AddDays(daysFromNow),
                durationMinutes, null, null, null));

        Assert.True(result.IsFailure);
        Assert.Empty(app.Interviews);
        Assert.Equal(0, proxy.SaveCount);
    }

    private sealed record TestCurrentUser(string? UserId) : ICurrentUserService
    {
        public bool IsAuthenticated => UserId is not null;
    }

    private static ScheduleConflictService CreateConflicts() => new(
        DispatchProxy.Create<ICalendarRepository, EmptyCalendarProxy>(), null!, null!);

    public class EmptyCalendarProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(ICalendarRepository.GetApplicationsAsync) => Task.FromResult<IReadOnlyList<JobApplication>>([]),
            nameof(ICalendarRepository.GetEventsAsync) => Task.FromResult<IReadOnlyList<CalendarEvent>>([]),
            _ => throw new NotSupportedException(method?.Name)
        };
    }

    public class ApplicationRepositoryProxy : DispatchProxy
    {
        public JobApplication? Application { get; set; }
        public int SaveCount { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(IJobApplicationRepository.GetByIdAsync))
                return Task.FromResult(Application);
            if (method?.Name == nameof(IJobApplicationRepository.UpdateAsync))
            {
                SaveCount++;
                return Task.CompletedTask;
            }
            throw new NotSupportedException(method?.Name);
        }
    }
}
