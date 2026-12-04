using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Infrastructure.Persistence.Repositories
{
    public class JobApplicationRepository : BaseRepository<JobApplication, ApplicationId>, IJobApplicationRepository
    {
        public JobApplicationRepository(AppDbContext context) : base(context)
        {
        }

        public override async Task<JobApplication?> GetByIdAsync(ApplicationId id, CancellationToken ct = default)
        {
            return await _dbSet
                .Include("_interviews")
                .Include("_history")
                .Include(a => a.Offer)
                .FirstOrDefaultAsync(a => a.Id == id, ct);
        }

        // GetByIdAsync returns a tracked graph. DbSet.Update would mark new child rows Modified.
        public override async Task UpdateAsync(JobApplication entity, CancellationToken ct = default)
        {
            if (_context.Entry(entity).State == EntityState.Detached)
                throw new InvalidOperationException("Application updates require a tracked entity.");
            await _context.SaveChangesAsync(ct);
        }

        public async Task UpdateWithStatusChangeAsync(JobApplication application, StatusChange statusChange, CancellationToken ct = default)
        {
            if (_context.Entry(application).State == EntityState.Detached)
                throw new InvalidOperationException("Application updates require a tracked entity.");
            _context.Entry(statusChange).State = EntityState.Added;
            await _context.SaveChangesAsync(ct);
        }

        public async Task<IReadOnlyList<JobApplication>> GetByUserIdAsync(string userId, CancellationToken ct = default)
        {
            return await _dbSet
                .AsNoTracking()
                .Include("_interviews")
                .Include("_history")
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.AppliedDate)
                .ToListAsync(ct);
        }
    }
}
