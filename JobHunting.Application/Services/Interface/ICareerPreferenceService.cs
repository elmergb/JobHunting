using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;

namespace JobHunting.Application.Services.Interface;

public interface ICareerPreferenceService
{
    Task<Result<CareerPreferencesResponse>> GetAsync(CancellationToken ct = default);
    Task<Result<CareerPreferencesResponse>> UpdateAsync(SaveCareerPreferencesRequest request, CancellationToken ct = default);
    Task<Result<CareerPreferencesResponse>> CompleteAsync(SaveCareerPreferencesRequest request, CancellationToken ct = default);
    Task<Result<CareerPreferencesResponse>> SkipAsync(CancellationToken ct = default);
}
