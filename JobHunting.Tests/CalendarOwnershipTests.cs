using System.Reflection;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;

namespace JobHunting.Tests;

public class CalendarOwnershipTests
{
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
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(ICalendarRepository.AddAsync)) { Added++; return Task.CompletedTask; }
            if (method?.Name == nameof(ICalendarRepository.GetEventsAsync)) return Task.FromResult(Events);
            if (method?.Name == nameof(ICalendarRepository.GetApplicationsAsync)) return Task.FromResult<IReadOnlyList<JobApplication>>([]);
            throw new NotSupportedException(method?.Name);
        }
    }
}
