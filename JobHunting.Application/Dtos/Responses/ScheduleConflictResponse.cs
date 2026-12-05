namespace JobHunting.Application.Dtos.Responses;

public sealed record ScheduleConflictResponse(string Id, string EventType, string Title,
    string? ApplicationId, string? CompanyName, DateTime StartAt, DateTime EndAt, int OverlapMinutes);
