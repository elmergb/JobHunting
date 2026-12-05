using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Repositories;

namespace JobHunting.Application.Services.Service;

public sealed class ScheduleConflictService(ICalendarRepository calendar, ICompanyRepository companies,
    IJobApplicationRepository applications)
{
    public async Task<Error?> CheckAsync(string userId, DateTime start, DateTime end,
        string? excludedId, IReadOnlyList<string>? acknowledgedIds, CancellationToken ct)
    {
        var conflicts = new List<ScheduleConflictResponse>();
        var apps = await calendar.GetApplicationsAsync(userId, start, end, start.Date, end.Date, ct);
        foreach (var app in apps)
        {
            string? company = null;
            foreach (var interview in app.Interviews.Where(x => x.Status == InterviewStatus.Scheduled &&
                x.ScheduledAt < end && x.EndAt > start && $"interview:{x.Id.Value}" != excludedId))
            {
                company ??= (await companies.GetByIdAsync(app.CompanyId, ct))?.Name;
                conflicts.Add(new($"interview:{interview.Id.Value}", "Interview", app.JobTitle + " interview",
                    app.Id.Value.ToString(), company, AsUtc(interview.ScheduledAt), AsUtc(interview.EndAt),
                    Minutes(start, end, interview.ScheduledAt, interview.EndAt)));
            }
        }
        foreach (var item in await calendar.GetEventsAsync(userId, start, end, ct))
        {
            if ($"event:{item.Id}" == excludedId || item.IsAllDay && item.EventType == CalendarEventType.Reminder ||
                !item.IsAllDay && item.EndAt is null) continue;
            var itemEnd = item.EndAt ?? item.StartAt.AddDays(1);
            if (item.StartAt >= end || itemEnd <= start) continue;
            string? company = null;
            if (item.ApplicationId is { } appId)
            {
                var linked = await applications.GetByIdAsync(appId, ct);
                if (linked?.UserId == userId) company = (await companies.GetByIdAsync(linked.CompanyId, ct))?.Name;
            }
            conflicts.Add(new($"event:{item.Id}", item.EventType.ToString(), item.Title,
                item.ApplicationId?.Value.ToString(), company, AsUtc(item.StartAt), AsUtc(itemEnd),
                Minutes(start, end, item.StartAt, itemEnd)));
        }
        var acknowledged = acknowledgedIds?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
        var unseen = conflicts.Where(x => !acknowledged.Contains(x.Id)).ToList();
        return unseen.Count == 0 ? null : Error.Conflict("This time overlaps another activity.", "schedule_conflict", conflicts);
    }

    private static int Minutes(DateTime start, DateTime end, DateTime otherStart, DateTime otherEnd) =>
        Math.Max(1, (int)Math.Ceiling(((end < otherEnd ? end : otherEnd) - (start > otherStart ? start : otherStart)).TotalMinutes));
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
