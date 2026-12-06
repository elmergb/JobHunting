using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;

namespace JobHunting.Application.Services.Interface;

public interface IJobPostingService
{
    Task<Result<JobPostingPage>> SearchAsync(JobPostingQuery query, CancellationToken ct);
    Task<Result<JobPostingResponse>> GetAsync(Guid id, CancellationToken ct);
}
