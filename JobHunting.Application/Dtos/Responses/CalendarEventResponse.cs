using JobHunting.Domain.Entities;

namespace JobHunting.Application.Dtos.Responses;

public sealed record CalendarEventResponse(Guid Id, Guid? ApplicationId, CalendarEventType EventType,
    string Title, string? Description, DateTime StartAt, DateTime? EndAt, bool IsAllDay,
    DateTime CreatedAt, DateTime UpdatedAt);
