using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Application.Services.Interface
{
    public interface IJobApplicationService
    {
        Task<Result<ApplicationResponse>> CreateAsync(CreateJobApplicationRequest request, CancellationToken ct = default);
        Task<Result<ApplicationResponse>> UpdateAsync(Guid applicationId, UpdateJobApplicationRequest request, CancellationToken ct = default);
        Task<Result<ApplicationResponse>> MoveStatusAsync(Guid applicationId, MoveStatusRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(Guid applicationId, CancellationToken ct = default);
        Task<Result<InterviewResponse>> ScheduleInterviewAsync(Guid applicationId, ScheduleInterviewRequest request, CancellationToken ct = default);
        Task<Result<InterviewResponse>> GetInterviewAsync(Guid applicationId, Guid interviewId, CancellationToken ct = default);
        Task<Result<InterviewResponse>> RescheduleInterviewAsync(Guid applicationId, Guid interviewId, ScheduleInterviewRequest request, CancellationToken ct = default);
        Task<Result<InterviewResponse>> CancelInterviewAsync(Guid applicationId, Guid interviewId, string reason, CancellationToken ct = default);
        Task<Result> DeleteInterviewAsync(Guid applicationId, Guid interviewId, CancellationToken ct = default);
        Task<Result<ApplicationResponse>> GetByIdAsync(Guid applicationId, CancellationToken ct = default);
        Task<Result<IReadOnlyList<ApplicationResponse>>> GetUserPipelineAsync(CancellationToken ct = default);
    }
}
