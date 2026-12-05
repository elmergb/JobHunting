using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.ValueObjects;

namespace JobHunting.Tests;

public class CalendarDomainTests
{
    [Fact]
    public void WishlistAndSkippedStagesHaveNoFabricatedApplicationDate()
    {
        var app = JobApplication.Create("owner", CompanyId.New(), "Engineer", null, ApplicationSource.LinkedIn(""));
        Assert.Null(app.AppliedDate);
        app.MoveToStatus(ApplicationStatus.Interview);
        Assert.Null(app.AppliedDate);
    }

    [Fact]
    public void InterviewRescheduleUpdatesEndTime()
    {
        var app = JobApplication.Create("owner", CompanyId.New(), "Engineer", null, ApplicationSource.LinkedIn(""));
        var interview = app.ScheduleInterview(InterviewType.PhoneScreen, DateTime.UtcNow.AddDays(1), TimeSpan.FromMinutes(30));
        var next = DateTime.UtcNow.AddDays(2);
        interview.Reschedule(InterviewType.PhoneScreen, next, TimeSpan.FromMinutes(45), null);
        Assert.Equal(next.AddMinutes(45), interview.EndAt);
    }

    [Fact]
    public void AllDayEventRequiresMidnightAndOrderedDates()
    {
        var date = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        Assert.Throws<DomainException>(() => CalendarEvent.Create("owner", null, CalendarEventType.Reminder, "Task", null,
            date.AddHours(1), date.AddDays(1), true));
        var item = CalendarEvent.Create("owner", null, CalendarEventType.Reminder, "Task", null, date, date.AddDays(1), true);
        Assert.True(item.IsAllDay);
        Assert.Equal("owner", item.UserId);
    }

    [Fact]
    public void TimedEventRequiresAnEndAfterItsStart()
    {
        var start = DateTime.UtcNow.AddDays(1);
        Assert.Throws<DomainException>(() => CalendarEvent.Create("owner", null, CalendarEventType.FollowUp,
            "Follow up", null, start, null, false));
        Assert.Throws<DomainException>(() => CalendarEvent.Create("owner", null, CalendarEventType.FollowUp,
            "Follow up", null, start, start, false));
    }
}
