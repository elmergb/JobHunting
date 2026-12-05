using System.Reflection;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;

namespace JobHunting.Tests;

public class CalendarOwnershipTests
{
    [Fact]
    public async Task CancelledInterviewIsAbsentFromCalendarButRemainsOnApplication()
    {
        var application = JobApplication.Create("owner", CompanyId.New(), "Engineer", null, ApplicationSource.LinkedIn(""));
        var scheduled = application.ScheduleInterview(InterviewType.PhoneScreen, DateTime.UtcNow.AddDays(1), TimeSpan.FromMinutes(30));
        var cancelled = application.ScheduleInterview(InterviewType.Onsite, DateTime.UtcNow.AddDays(2), TimeSpan.FromMinutes(45));
        cancelled.Cancel("Cancelled from calendar");
        var calendar = DispatchProxy.Create<ICalendarRepository, CalendarProxy>();
        ((CalendarProxy)calendar).Applications = [application];
        var companies = DispatchProxy.Create<ICompanyRepository, CompanyProxy>();
        var service = new CalendarService(calendar, null!, companies, new CurrentUser("owner"), null!);

        var result = await service.ListAsync(DateTime.UtcNow, DateTime.UtcNow.AddDays(4), null, null, null, default);

        Assert.True(result.IsSuccess);
        var interviews = result.Value!.Where(x => x.SourceType == "Interview").ToList();
        Assert.Single(interviews);
        Assert.Equal(scheduled.Id.Value, interviews[0].SourceId);
        Assert.Contains(cancelled, application.Interviews);
    }

    [Fact]
    public async Task ManualEventCannotLinkAnotherUsersApplication()
    {
        var apps = DispatchProxy.Create<IJobApplicationRepository, ApplicationProxy>();
        ((ApplicationProxy)apps).Application = JobApplication.Create("other", CompanyId.New(), "Engineer", null, ApplicationSource.LinkedIn(""));
        var events = DispatchProxy.Create<ICalendarRepository, CalendarProxy>();
        var service = new CalendarService(events, apps, null!, new CurrentUser("owner"),
            new ScheduleConflictService(events, null!, apps));
        var request = new CalendarEventRequest(((ApplicationProxy)apps).Application!.Id.Value,
            CalendarEventType.FollowUp, "Follow up", null, DateTime.UtcNow.AddDays(1), null, false);

        var result = await service.CreateAsync(request, default);

        Assert.True(result.IsFailure);
        Assert.Equal("Application not found", result.Error!.Message);
        Assert.Equal(0, ((CalendarProxy)events).Added);
    }

    [Fact]
    public async Task ManualEventRequiresAcknowledgementForOverlap()
    {
        var existing = CalendarEvent.Create("owner", null, CalendarEventType.FollowUp, "Existing", null,
            DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddHours(1), false);
        var events = DispatchProxy.Create<ICalendarRepository, CalendarProxy>();
        ((CalendarProxy)events).Events = [existing];
        var applications = DispatchProxy.Create<IJobApplicationRepository, ApplicationProxy>();
        var service = new CalendarService(events, applications, null!, new CurrentUser("owner"),
            new ScheduleConflictService(events, null!, applications));
        var start = existing.StartAt.AddMinutes(15);
        var request = new CalendarEventRequest(null, CalendarEventType.Assessment, "Assessment", null,
            start, start.AddMinutes(30), false);

        var warned = await service.CreateAsync(request, default);
        Assert.True(warned.IsFailure);
        Assert.Equal("schedule_conflict", warned.Error!.Code);
        Assert.Equal(0, ((CalendarProxy)events).Added);

        var confirmed = await service.CreateAsync(request with { AcknowledgedConflictIds = [$"event:{existing.Id}"] }, default);
        Assert.True(confirmed.IsSuccess);
        Assert.Equal(1, ((CalendarProxy)events).Added);
    }

    private sealed record CurrentUser(string? UserId) : ICurrentUserService
    {
        public bool IsAuthenticated => UserId is not null;
    }

    public class ApplicationProxy : DispatchProxy
    {
        public JobApplication? Application { get; set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method?.Name == nameof(IJobApplicationRepository.GetByIdAsync)
                ? Task.FromResult(Application) : throw new NotSupportedException(method?.Name);
    }

    public class CalendarProxy : DispatchProxy
    {
        public int Added { get; private set; }
        public IReadOnlyList<CalendarEvent> Events { get; set; } = [];
        public IReadOnlyList<JobApplication> Applications { get; set; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(ICalendarRepository.AddAsync)) { Added++; return Task.CompletedTask; }
            if (method?.Name == nameof(ICalendarRepository.GetEventsAsync)) return Task.FromResult(Events);
            if (method?.Name == nameof(ICalendarRepository.GetApplicationsAsync)) return Task.FromResult(Applications);
            throw new NotSupportedException(method?.Name);
        }
    }

    public class CompanyProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method?.Name == nameof(ICompanyRepository.GetByIdAsync)
                ? Task.FromResult<Company?>(null) : throw new NotSupportedException(method?.Name);
    }
}
