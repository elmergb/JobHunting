namespace JobHunting.Application.Dtos.Responses;

public sealed record CalendarEntryResponse(string Id, Guid SourceId, string SourceType, string EventType,
    string Title, DateTime StartAt, DateTime? EndAt, bool IsAllDay, Guid? ApplicationId,
    string? JobTitle, string? CompanyName, string? Status, bool CanEdit, bool CanDelete,
    string? Description = null);
