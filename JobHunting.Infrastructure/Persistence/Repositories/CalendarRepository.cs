using JobHunting.Application.Services.Interface;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobHunting.Infrastructure.Persistence.Repositories;

public sealed class CalendarRepository(AppDbContext db) : ICalendarRepository
{
    public async Task<IReadOnlyList<JobApplication>> GetApplicationsAsync(string userId, DateTime start, DateTime end, DateTime startDate, DateTime endDate, CancellationToken ct) =>

        await db.JobApplications.AsNoTracking().Include("_interviews").Include(x => x.Offer)
            .Where(x => x.UserId == userId &&
                (x.AppliedDate >= startDate && x.AppliedDate < endDate ||
                 db.Set<Interview>().Any(i => i.ApplicationId == x.Id && i.Status != InterviewStatus.Cancelled && i.ScheduledAt < end && i.EndAt > start) ||
                 x.Offer != null && x.Offer.Deadline >= start && x.Offer.Deadline < end))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(string userId, DateTime start, DateTime end, CancellationToken ct) =>
        await db.CalendarEvents.AsNoTracking().Where(x => x.UserId == userId && x.StartAt < end &&
            (x.EndAt != null ? x.EndAt > start : x.IsAllDay ? x.StartAt.AddDays(1) > start : x.StartAt >= start)).ToListAsync(ct);

    public Task<CalendarEvent?> GetEventAsync(Guid id, string userId, CancellationToken ct) =>
        db.CalendarEvents.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
    public async Task AddAsync(CalendarEvent item, CancellationToken ct)
    { 
        db.CalendarEvents.Add(item); 
        await db.SaveChangesAsync(ct); 
    }
    public Task SaveAsync(CancellationToken ct) => 
        db.SaveChangesAsync(ct);
    public async Task DeleteAsync(CalendarEvent item, CancellationToken ct)
    { 
        db.CalendarEvents.Remove(item); 
        await db.SaveChangesAsync(ct); 
    }
}
