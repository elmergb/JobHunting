using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JobHunting.Infrastructure.Persistence.Repositories;

public sealed class UserCareerPreferenceRepository(AppDbContext db) : IUserCareerPreferenceRepository
{
    public Task<UserCareerPreference?> GetByUserIdAsync(UserId userId, CancellationToken ct) =>
        db.UserCareerPreferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);

    public async Task AddAsync(UserCareerPreference preference, CancellationToken ct) =>
        await db.UserCareerPreferences.AddAsync(preference, ct);
}
