using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;

namespace JobHunting.Domain.Repositories;

public interface IUserCareerPreferenceRepository
{
    Task<UserCareerPreference?> GetByUserIdAsync(UserId userId, CancellationToken ct);
    Task AddAsync(UserCareerPreference preference, CancellationToken ct);
}
