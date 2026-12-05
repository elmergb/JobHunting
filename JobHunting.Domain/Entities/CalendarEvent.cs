using JobHunting.Domain.Exceptions;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Domain.Entities;

public enum CalendarEventType { FollowUp, Assessment, ApplicationDeadline, Reminder, Other }

public sealed class CalendarEvent
{
    public Guid Id { get; private set; }
    public string UserId { get; private set; } = "";
    public ApplicationId? ApplicationId { get; private set; }
    public CalendarEventType EventType { get; private set; }
    public string Title { get; private set; } = "";
    public string? Description { get; private set; }
    public DateTime StartAt { get; private set; }
    public DateTime? EndAt { get; private set; }
    public bool IsAllDay { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private CalendarEvent() { }

    public static CalendarEvent Create(string userId, Guid? applicationId, CalendarEventType type,
        string title, string? description, DateTime startAt, DateTime? endAt, bool isAllDay)
    {
        var item = new CalendarEvent { Id = Guid.NewGuid(), UserId = userId, CreatedAt = DateTime.UtcNow };
        item.Update(applicationId, type, title, description, startAt, endAt, isAllDay);
        return item;
    }

    public void Update(Guid? applicationId, CalendarEventType type, string title, string? description,
        DateTime startAt, DateTime? endAt, bool isAllDay)
    {
        Validate(type, title, description, startAt, endAt, isAllDay);
        ApplicationId = applicationId is { } id ? new ApplicationId(id) : null;
        EventType = type;
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        StartAt = startAt;
        EndAt = endAt;
        IsAllDay = isAllDay;
        UpdatedAt = DateTime.UtcNow;
    }

    public static void Validate(CalendarEventType type, string title, string? description,
        DateTime startAt, DateTime? endAt, bool isAllDay)
    {
        if (!Enum.IsDefined(type)) throw new DomainException("Invalid calendar event type");
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Event title is required");
        if (title.Length > 200 || description?.Length > 2000) throw new DomainException("Event text is too long");
        if (startAt == default || endAt is { } end && end <= startAt)
            throw new DomainException("Event end must be after its start");
        if (startAt.Kind != DateTimeKind.Utc || endAt is { Kind: not DateTimeKind.Utc })
            throw new DomainException("Event times must use UTC");
        if (!isAllDay && endAt is null)
            throw new DomainException("A timed event needs an end time");
        if (isAllDay && (startAt.TimeOfDay != TimeSpan.Zero || endAt is { TimeOfDay: var time } && time != TimeSpan.Zero))
            throw new DomainException("All-day events must use midnight date boundaries");
    }
}
