using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using CompanyId = JobHunting.Domain.Primatives.CompanyId;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;
using JobHunting.Domain.Repositories;

namespace JobHunting.Application.Services.Service;

public sealed class CalendarService(ICalendarRepository calendar, IJobApplicationRepository applications,
    ICompanyRepository companies, ICurrentUserService currentUser, ScheduleConflictService conflicts)
{
    private string? UserId => currentUser.UserId;

    public async Task<Result<IReadOnlyList<CalendarEntryResponse>>> ListAsync(DateTime start, DateTime end, DateTime? startDate, DateTime? endDate, string? type, CancellationToken ct)
    {
        if (UserId is null) return Result<IReadOnlyList<CalendarEntryResponse>>.Failure(Error.Unauthorized("Not authenticated"));
        if (start == default || end <= start || end > start.AddYears(2))
            return Result<IReadOnlyList<CalendarEntryResponse>>.Failure(Error.Invalid("A date range of up to two years is required"));

        var fromDate = startDate?.Date ?? start.Date;
        var toDate = endDate?.Date ?? end.Date;

        if (toDate <= fromDate) return Result<IReadOnlyList<CalendarEntryResponse>>.Failure(Error.Invalid("Invalid calendar date range"));

        var items = new List<CalendarEntryResponse>();
        var apps = await calendar.GetApplicationsAsync(UserId, start, end, fromDate, toDate, ct);
        var companyNames = new Dictionary<CompanyId, string?>();

        foreach (var app in apps)
        {
            if (!companyNames.TryGetValue(app.CompanyId, out var company))
            {
                company = (await companies.GetByIdAsync(app.CompanyId, ct))?.Name;
                companyNames[app.CompanyId] = company;
            }
            if (app.AppliedDate is { } applied && applied >= fromDate && applied < toDate)
                items.Add(new($"application:{app.Id.Value}", app.Id.Value, "Application", "ApplicationSubmitted",
                    app.JobTitle, applied.Date, null, true, app.Id.Value, app.JobTitle, company, null, true, false));
            foreach (var interview in app.Interviews.Where(x => x.Status != InterviewStatus.Cancelled && x.ScheduledAt < end && x.EndAt > start))
                items.Add(new($"interview:{interview.Id.Value}", interview.Id.Value, "Interview", interview.Type.ToString(),
                    app.JobTitle + " interview", AsUtc(interview.ScheduledAt), AsUtc(interview.EndAt), false,
                    app.Id.Value, app.JobTitle, company, interview.Status.ToString(), true, true));
            if (app.Offer?.Deadline is { } deadline && deadline >= start && deadline < end)
                items.Add(new($"offer:{app.Offer.Id.Value}", app.Offer.Id.Value, "Offer", "OfferDeadline",
                    app.JobTitle + " offer deadline", AsUtc(deadline), null, false, app.Id.Value, app.JobTitle, company,
                    app.Offer.Status.ToString(), false, false));
        }
        foreach (var item in await calendar.GetEventsAsync(UserId, start, end, ct))
        {
            JobApplication? linked = null;
            string? linkedCompany = null;
            if (item.ApplicationId is { } linkedId)
            {
                linked = await applications.GetByIdAsync(linkedId, ct);
                if (linked?.UserId == UserId)
                    linkedCompany = (await companies.GetByIdAsync(linked.CompanyId, ct))?.Name;
                else linked = null;
            }
            items.Add(new($"event:{item.Id}", item.Id, "CalendarEvent", item.EventType.ToString(), item.Title,
                AsUtc(item.StartAt), item.EndAt is { } eventEnd ? AsUtc(eventEnd) : null, item.IsAllDay,
                item.ApplicationId?.Value, linked?.JobTitle, linkedCompany, null, true, true, item.Description));
        }
        return Result<IReadOnlyList<CalendarEntryResponse>>.Success(items
            .Where(x => string.IsNullOrWhiteSpace(type) || x.SourceType.Equals(type, StringComparison.OrdinalIgnoreCase) || x.EventType.Equals(type, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.StartAt).ToList());
    }

    public async Task<Result<CalendarEventResponse>> CreateAsync(CalendarEventRequest request, CancellationToken ct)
    {
        if (UserId is null) return Result<CalendarEventResponse>.Failure(Error.Unauthorized("Not authenticated"));
        var error = await ValidateLinkAsync(request.ApplicationId, ct);
        if (error is not null) return Result<CalendarEventResponse>.Failure(error);
        CalendarEvent.Validate(request.EventType, request.Title, request.Description, request.StartAt, request.EndAt, request.IsAllDay);
        if (!(request.IsAllDay && request.EventType == CalendarEventType.Reminder))
        {
            var conflict = await conflicts.CheckAsync(UserId, request.StartAt, request.EndAt ?? request.StartAt.AddDays(1),
                null, request.AcknowledgedConflictIds, ct);
            if (conflict is not null) return Result<CalendarEventResponse>.Failure(conflict);
        }
        var item = CalendarEvent.Create(UserId, request.ApplicationId, request.EventType, request.Title,
            request.Description, request.StartAt, request.EndAt, request.IsAllDay);
        await calendar.AddAsync(item, ct);
        return Result<CalendarEventResponse>.Success(Map(item));
    }

    public async Task<Result<CalendarEventResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        if (UserId is null) return Result<CalendarEventResponse>.Failure(Error.Unauthorized("Not authenticated"));
        var item = await calendar.GetEventAsync(id, UserId, ct);
        return item is null ? Result<CalendarEventResponse>.Failure(Error.NotFound("Event not found")) : Result<CalendarEventResponse>.Success(Map(item));
    }

    public async Task<Result<CalendarEventResponse>> UpdateAsync(Guid id, CalendarEventRequest request, CancellationToken ct)
    {
        if (UserId is null) return Result<CalendarEventResponse>.Failure(Error.Unauthorized("Not authenticated"));
        var item = await calendar.GetEventAsync(id, UserId, ct);
        if (item is null) return Result<CalendarEventResponse>.Failure(Error.NotFound("Event not found"));
        var error = await ValidateLinkAsync(request.ApplicationId, ct);
        if (error is not null) return Result<CalendarEventResponse>.Failure(error);
        CalendarEvent.Validate(request.EventType, request.Title, request.Description, request.StartAt, request.EndAt, request.IsAllDay);
        if (!(request.IsAllDay && request.EventType == CalendarEventType.Reminder))
        {
            var conflict = await conflicts.CheckAsync(UserId, request.StartAt, request.EndAt ?? request.StartAt.AddDays(1),
                $"event:{id}", request.AcknowledgedConflictIds, ct);
            if (conflict is not null) return Result<CalendarEventResponse>.Failure(conflict);
        }
        item.Update(request.ApplicationId, request.EventType, request.Title, request.Description,
            request.StartAt, request.EndAt, request.IsAllDay);
        await calendar.SaveAsync(ct);
        return Result<CalendarEventResponse>.Success(Map(item));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (UserId is null) return Result.Failure(Error.Unauthorized("Not authenticated"));
        var item = await calendar.GetEventAsync(id, UserId, ct);
        if (item is null) return Result.Failure(Error.NotFound("Event not found"));
        await calendar.DeleteAsync(item, ct);
        return Result.Success();
    }

    private async Task<Error?> ValidateLinkAsync(Guid? applicationId, CancellationToken ct)
    {
        if (applicationId is null) return null;
        var app = await applications.GetByIdAsync(new ApplicationId(applicationId.Value), ct);
        return app?.UserId == UserId ? null : Error.NotFound("Application not found");
    }

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    private static CalendarEventResponse Map(CalendarEvent item) => new(item.Id, item.ApplicationId?.Value,
        item.EventType, item.Title, item.Description, AsUtc(item.StartAt), item.EndAt is { } end ? AsUtc(end) : null,
        item.IsAllDay, AsUtc(item.CreatedAt), AsUtc(item.UpdatedAt));
}
