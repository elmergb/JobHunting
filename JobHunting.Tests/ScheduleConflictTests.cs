using System.Reflection;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;
using JobHunting.Domain.Primatives;

namespace JobHunting.Tests;

public class ScheduleConflictTests
{
    [Fact]
    public async Task FindsInterviewAndManualEventButSkipsCancelledAndAllDayReminder()
    {
        var start = DateTime.UtcNow.AddDays(2);
        var app = JobApplication.Create("owner", CompanyId.New(), "Engineer", null, ApplicationSource.LinkedIn(""));
        app.ScheduleInterview(InterviewType.PhoneScreen, start.AddMinutes(10), TimeSpan.FromMinutes(30));
        var cancelled = app.ScheduleInterview(InterviewType.Onsite, start.AddMinutes(5), TimeSpan.FromMinutes(20));
        cancelled.Cancel("Cancelled");
        var manual = CalendarEvent.Create("owner", null, CalendarEventType.FollowUp, "Recruiter call", null,
            start.AddMinutes(15), start.AddMinutes(45), false);
        var midnight = start.Date;
        var reminder = CalendarEvent.Create("owner", null, CalendarEventType.Reminder, "Remember", null,
            midnight, midnight.AddDays(1), true);
        var calendar = DispatchProxy.Create<ICalendarRepository, CalendarProxy>();
        ((CalendarProxy)calendar).Apps = [app];
        ((CalendarProxy)calendar).Events = [manual, reminder];
        var companies = DispatchProxy.Create<ICompanyRepository, CompanyProxy>();
        ((CompanyProxy)companies).Company = Company.Create("Example Co");
        var service = new ScheduleConflictService(calendar, companies, null!);

        var warning = await service.CheckAsync("owner", start, start.AddMinutes(30), null, null, default);
        var conflicts = Assert.IsAssignableFrom<IReadOnlyList<ScheduleConflictResponse>>(warning!.Details);
        Assert.Equal(2, conflicts.Count);
        Assert.Contains(conflicts, item => item.EventType == "Interview" && item.CompanyName == "Example Co" && item.OverlapMinutes == 20);
        Assert.Contains(conflicts, item => item.EventType == "FollowUp" && item.OverlapMinutes == 15);

        Assert.Null(await service.CheckAsync("owner", start.AddMinutes(45), start.AddMinutes(60), null, null, default));
        Assert.Null(await service.CheckAsync("owner", start, start.AddMinutes(30), null,
            conflicts.Select(item => item.Id).ToList(), default));
        Assert.NotNull(await service.CheckAsync("owner", start, start.AddMinutes(30), null,
            [conflicts[0].Id], default));
        var withoutCurrentInterview = await service.CheckAsync("owner", start, start.AddMinutes(30),
            conflicts.Single(item => item.EventType == "Interview").Id, null, default);
        Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<ScheduleConflictResponse>>(withoutCurrentInterview!.Details));
    }

    public class CalendarProxy : DispatchProxy
    {
        public IReadOnlyList<JobApplication> Apps { get; set; } = [];
        public IReadOnlyList<CalendarEvent> Events { get; set; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(ICalendarRepository.GetApplicationsAsync) => Task.FromResult(Apps),
            nameof(ICalendarRepository.GetEventsAsync) => Task.FromResult(Events),
            _ => throw new NotSupportedException(method?.Name)
        };
    }

    public class CompanyProxy : DispatchProxy
    {
        public Company? Company { get; set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            nameof(ICompanyRepository.GetByIdAsync) => Task.FromResult(Company),
            _ => throw new NotSupportedException(method?.Name)
        };
    }
}
