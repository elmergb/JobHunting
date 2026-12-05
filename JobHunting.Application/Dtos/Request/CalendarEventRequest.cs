using JobHunting.Domain.Entities;

namespace JobHunting.Application.Dtos.Request;

public sealed record CalendarEventRequest(Guid? ApplicationId, CalendarEventType EventType, string Title,
    string? Description, DateTime StartAt, DateTime? EndAt, bool IsAllDay,
    IReadOnlyList<string>? AcknowledgedConflictIds = null);
