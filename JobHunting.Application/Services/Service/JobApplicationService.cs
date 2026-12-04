using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using JobHunting.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;
using CompanyId = JobHunting.Domain.Primatives.CompanyId;
using Microsoft.Extensions.Logging;

namespace JobHunting.Application.Services.Service
{
    public class JobApplicationService : IJobApplicationService
    {
        private readonly IJobApplicationRepository _applicationRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<JobApplicationService> _logger;
        private readonly ICurrentUserService _currentUser;
   
        public JobApplicationService(
            IJobApplicationRepository applicationRepository,
            ICompanyRepository companyRepository,
            IUnitOfWork unitOfWork,
            ILogger<JobApplicationService> logger,
            ICurrentUserService currentUser)
        {
            _applicationRepository = applicationRepository;
            _companyRepository = companyRepository;
            _unitOfWork = unitOfWork;
            _logger = logger;
            _currentUser = currentUser;
        }

        public async Task<Result<ApplicationResponse>> CreateAsync(CreateJobApplicationRequest request, CancellationToken ct = default)
        {
            var userId = _currentUser.UserId!;

            if (request.Company is null || string.IsNullOrWhiteSpace(request.Company.Name))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Company name is required"));
            if (request.Application is null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Application details are required"));

            if (string.IsNullOrWhiteSpace(request.Application.JobTitle))
                return Result<ApplicationResponse>.Failure(Error.Invalid("JobTitle is required"));

            if (string.IsNullOrWhiteSpace(request.Application.SourceType))
                return Result<ApplicationResponse>.Failure(Error.Invalid("SourceType is required"));

            if (string.IsNullOrWhiteSpace(request.Application.WorkType))
                return Result<ApplicationResponse>.Failure(Error.Invalid("WorkType is required"));

            Money? salaryExpectation = null;
            if (request.Application.SalaryExpectation.HasValue && request.Application.SalaryExpectation.Value > 0)
            {
                var currency = string.IsNullOrWhiteSpace(request.Application.SalaryCurrency) ? "PHP" : request.Application.SalaryCurrency;
                salaryExpectation = new Money(request.Application.SalaryExpectation.Value, currency);
            }

            if (!Enum.TryParse<SourceType>(request.Application.SourceType, ignoreCase: true, out var sourceType))
            {
                return Result<ApplicationResponse>.Failure(
                    Error.Invalid($"Invalid SourceType: {request.Application.SourceType}"));
            }

            if (!Enum.TryParse<WorkType>(request.Application.WorkType, ignoreCase: true, out var workType))
            {
                return Result<ApplicationResponse>.Failure(
                    Error.Invalid($"Invalid WorkType: {request.Application.WorkType}"));
            }

            ApplicationSource source = sourceType switch
            {
                SourceType.LinkedIn => ApplicationSource.LinkedIn(request.Application.SourceUrl ?? ""),
                SourceType.Referral => ApplicationSource.Referral(request.Application.ReferralName ?? ""),
                _ => new ApplicationSource 
                { 
                    Type = sourceType,
                    Url = request.Application.SourceUrl,
                    ReferralContactName = request.Application.ReferralName
                }
            };

            var companyName = request.Company.Name.Trim();
            var requestedStatus = request.Application.Status ?? "Applied";
            if (requestedStatus == "Offer")
                return Result<ApplicationResponse>.Failure(Error.Invalid("An offer requires offer details and cannot be added from this form"));
            if (requestedStatus is not ("Applied" or "Screening" or "Interview" or "Rejected"))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid application status"));

            var response = await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var company = await _companyRepository.GetOrCreateByNameAsync(companyName, request.Company.Location, ct);
                var savedApplication = JobApplication.Create(
                    userId: userId,
                    companyId: company.Id,
                    jobTitle: request.Application.JobTitle,
                    JobDescription: request.Application.JobDescription,
                    source: source,
                    salaryExpectation: salaryExpectation,
                    workType: workType);
                if (request.Application.PostedSalaryAmount is > 0)
                    savedApplication.SetPostedSalaryRange(new Money(request.Application.PostedSalaryAmount.Value, request.Application.SalaryCurrency ?? "USD"));
                savedApplication.Apply(request.Application.AppliedDate ?? DateTime.UtcNow);
                if (requestedStatus is "Screening" or "Interview")
                    savedApplication.MoveToStatus(ApplicationStatus.PhoneScreen);
                if (requestedStatus == "Interview")
                    savedApplication.MoveToStatus(ApplicationStatus.Technical);
                if (requestedStatus == "Rejected")
                    savedApplication.MoveToStatus(ApplicationStatus.Rejected);
                await _applicationRepository.AddAsync(savedApplication, ct);
                return MapToResponse(savedApplication, company);
            }, ct);

            return Result<ApplicationResponse>.Success(response);
        }

        public async Task<Result<ApplicationResponse>> GetByIdAsync(Guid applicationId, CancellationToken ct = default)
        {
            var appId = new ApplicationId(applicationId);
            var application = await _applicationRepository.GetByIdAsync(appId, ct);

            if (application is null)
                return Result<ApplicationResponse>.Failure(Error.NotFound("Application not found"));

            _logger.LogInformation($"application: {application.Id} - {application.JobTitle}");
            if (application.UserId != _currentUser.UserId)
                return Result<ApplicationResponse>.Failure(Error.NotFound("Application not found"));

            var company = await _companyRepository.GetByIdAsync(application.CompanyId, ct);
            var response = MapToResponse(application, company);
            return Result<ApplicationResponse>.Success(response);
        }

        public async Task<Result<IReadOnlyList<ApplicationResponse>>> GetUserPipelineAsync(CancellationToken ct = default)
        {
            var userId = _currentUser.UserId;

            if (userId is null)
                return Result<IReadOnlyList<ApplicationResponse>>.Failure(Error.Unauthorized("Not authenticated"));

            var applications = await _applicationRepository.GetByUserIdAsync(userId, ct);
            var companyCache = new Dictionary<CompanyId, Company?>();
            var responses = new List<ApplicationResponse>();
            foreach (var application in applications)
            {
                if (!companyCache.TryGetValue(application.CompanyId, out var company))
                {
                    company = await _companyRepository.GetByIdAsync(application.CompanyId, ct);
                    companyCache[application.CompanyId] = company;
                }
                responses.Add(MapToResponse(application, company));
            }
            return Result<IReadOnlyList<ApplicationResponse>>.Success(responses.AsReadOnly());
        }

        public async Task<Result<InterviewResponse>> ScheduleInterviewAsync(Guid applicationId, ScheduleInterviewRequest request, CancellationToken ct = default)
        {
            if (request.ScheduledAt <= DateTime.UtcNow)
                return Result<InterviewResponse>.Failure(Error.Invalid("Scheduled date must be in the future"));

            var appId = new ApplicationId(applicationId);
            var application = await _applicationRepository.GetByIdAsync(appId, ct);

            if (application is null)
                return Result<InterviewResponse>.Failure(Error.NotFound("Application not found"));

            // DomainException from ScheduleInterview bubbles up to GlobalExceptionMiddleware
            var interview = application.ScheduleInterview(
                type: request.Type,
                scheduledAt: request.ScheduledAt,
                duration: TimeSpan.FromMinutes(request.DurationMinutes),
                interviewer: request.InterviewerName != null
                    ? new ContactInfo { Name = request.InterviewerName, Role = request.InterviewerRole, Email = request.InterviewerEmail }
                    : null
            );

            await _applicationRepository.UpdateAsync(application, ct);

            var response = MapToInterviewResponse(interview);
            return Result<InterviewResponse>.Success(response);
        }

        public async Task<Result> MoveStatusAsync(Guid applicationId, MoveStatusRequest request, CancellationToken ct = default)
        {
            var appId = new ApplicationId(applicationId);
            var application = await _applicationRepository.GetByIdAsync(appId, ct);

            if (application is null)
                return Result.Failure(Error.NotFound("Application not found"));

            application.MoveToStatus(request.NewStatus, request.Reason);

            await _applicationRepository.UpdateAsync(application, ct);

            return Result.Success();
        }

        private static ApplicationResponse MapToResponse(JobApplication application, Company? company)
        {
            return new ApplicationResponse(
                Id: application.Id.Value,
                CompanyName: company?.Name ?? "Unknown Company",
                JobTitle: application.JobTitle,
                JobDescription: application.JobDescription,
                SalaryExpectation: application.SalaryExpectation,
                PostedSalaryRange: application.PostedSalaryRange,
                Source: application.Source,
                WorkType: application.WorkType,
                Status: application.Status,
                AppliedDate: application.AppliedDate,
                CreatedAt: application.CreatedAt,
                Interviews: application.Interviews
                    .Select(MapToInterviewResponse)
                    .ToList()
                    .AsReadOnly(),
                CompanyIndustry: company?.Industry,
                CompanySize: company?.Size?.ToString(),
                CompanyLocation: company?.Location is { } location
                    ? location.IsRemote ? "Remote" : string.Join(", ", new[] { location.City, location.State, location.Country }.Where(part => !string.IsNullOrWhiteSpace(part)))
                    : null,
                Notes: application.Notes,
                IsArchived: application.IsArchived
            );
        }

        private static InterviewResponse MapToInterviewResponse(Interview interview)
        {
            return new InterviewResponse(
                Id: interview.Id.Value,
                RoundNumber: interview.RoundNumber,
                Type: interview.Type,
                ScheduledAt: interview.ScheduledAt,
                Status: interview.Status,
                InterviewerName: interview.Interviewer?.Name
            );
        }
    }
}
