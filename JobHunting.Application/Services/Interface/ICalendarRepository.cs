using JobHunting.Domain.Entities;

namespace JobHunting.Application.Services.Interface;

public interface ICalendarRepository
{
    Task<IReadOnlyList<JobApplication>> GetApplicationsAsync(string userId, DateTime start, DateTime end, DateTime startDate, DateTime endDate, CancellationToken ct);
    Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(string userId, DateTime start, DateTime end, CancellationToken ct);
    Task<CalendarEvent?> GetEventAsync(Guid id, string userId, CancellationToken ct);
    Task AddAsync(CalendarEvent item, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    Task DeleteAsync(CalendarEvent item, CancellationToken ct);
}
