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
        private readonly IDocumentRepository _documentRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<JobApplicationService> _logger;
        private readonly ICurrentUserService _currentUser;
        private readonly ScheduleConflictService _conflicts;
   
        public JobApplicationService(
            IJobApplicationRepository applicationRepository,
            ICompanyRepository companyRepository,
            IDocumentRepository documentRepository,
            IUnitOfWork unitOfWork,
            ILogger<JobApplicationService> logger,
            ICurrentUserService currentUser,
            ScheduleConflictService conflicts)
        {
            _applicationRepository = applicationRepository;
            _companyRepository = companyRepository;
            _documentRepository = documentRepository;
            _unitOfWork = unitOfWork;
            _logger = logger;
            _currentUser = currentUser;
            _conflicts = conflicts;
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

            if (request.Application.EmploymentType is { } employmentType && !Enum.IsDefined(employmentType))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid employment type"));
            if (request.Application.Location is { } applicationLocation &&
                !applicationLocation.IsRemote && string.IsNullOrWhiteSpace(applicationLocation.City))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Application location city is required unless remote"));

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
            var initialStatus = requestedStatus switch
            {
                "Screening" => ApplicationStatus.Interview,
                "Rejected" => ApplicationStatus.Closed,
                _ when Enum.TryParse<ApplicationStatus>(requestedStatus, true, out var parsed) && Enum.IsDefined(parsed) => parsed,
                _ => (ApplicationStatus)(-1)
            };
            if (!Enum.IsDefined(initialStatus))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid application status"));
            var closureReason = requestedStatus == "Rejected" ? ApplicationClosureReason.Rejected : request.Application.ClosureReason;
            if (closureReason is { } selectedClosureReason && !Enum.IsDefined(selectedClosureReason))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid closure reason"));
            if (initialStatus != ApplicationStatus.Closed && closureReason is not null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Closure reason is only valid for Closed applications"));
            if (request.Application.AppliedDate == default(DateTime))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Applied date is invalid"));
            if (initialStatus == ApplicationStatus.Wishlist && request.Application.AppliedDate is not null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Wishlist applications cannot have an applied date"));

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
                savedApplication.SetEmploymentType(request.Application.EmploymentType);
                if (request.Application.Location is { } location)
                    savedApplication.SetLocation(location);
                if (request.Application.PostedSalaryAmount is > 0)
                    savedApplication.SetPostedSalaryRange(new Money(request.Application.PostedSalaryAmount.Value, request.Application.SalaryCurrency ?? "USD"));
                if (initialStatus == ApplicationStatus.Applied)
                    savedApplication.Apply(request.Application.AppliedDate ?? DateTime.UtcNow);
                else
                {
                    if (initialStatus != ApplicationStatus.Wishlist && request.Application.AppliedDate is { } actualAppliedDate)
                        savedApplication.SetAppliedDate(actualAppliedDate);
                    if (initialStatus != ApplicationStatus.Wishlist)
                        savedApplication.MoveToStatus(initialStatus, closureReason: closureReason);
                }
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
            var application = await OwnedApplicationAsync(applicationId, ct);

            if (application is null)
                return Result<InterviewResponse>.Failure(Error.NotFound("Application not found"));
            if (ValidateInterview(request) is { } validation)
                return Result<InterviewResponse>.Failure(validation);

            var conflict = await _conflicts.CheckAsync(application.UserId, request.ScheduledAt,
                request.ScheduledAt.AddMinutes(request.DurationMinutes), null, request.AcknowledgedConflictIds, ct);
            if (conflict is not null) return Result<InterviewResponse>.Failure(conflict);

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

        public async Task<Result<InterviewResponse>> GetInterviewAsync(Guid applicationId, Guid interviewId, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            var interview = application?.Interviews.FirstOrDefault(item => item.Id.Value == interviewId);
            return interview is null
                ? Result<InterviewResponse>.Failure(Error.NotFound("Interview not found"))
                : Result<InterviewResponse>.Success(MapToInterviewResponse(interview));
        }

        public async Task<Result<InterviewResponse>> RescheduleInterviewAsync(Guid applicationId, Guid interviewId, ScheduleInterviewRequest request, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            var interview = application?.Interviews.FirstOrDefault(item => item.Id.Value == interviewId);
            if (interview is null) return Result<InterviewResponse>.Failure(Error.NotFound("Interview not found"));
            if (ValidateInterview(request) is { } validation)
                return Result<InterviewResponse>.Failure(validation);
            var conflict = await _conflicts.CheckAsync(application!.UserId, request.ScheduledAt,
                request.ScheduledAt.AddMinutes(request.DurationMinutes), $"interview:{interviewId}", request.AcknowledgedConflictIds, ct);
            if (conflict is not null) return Result<InterviewResponse>.Failure(conflict);
            interview.Reschedule(request.Type, request.ScheduledAt, TimeSpan.FromMinutes(request.DurationMinutes),
                request.InterviewerName is null ? null : new ContactInfo { Name = request.InterviewerName, Role = request.InterviewerRole, Email = request.InterviewerEmail });
            await _applicationRepository.UpdateAsync(application!, ct);
            return Result<InterviewResponse>.Success(MapToInterviewResponse(interview));
        }

        public async Task<Result<InterviewResponse>> CancelInterviewAsync(Guid applicationId, Guid interviewId, string reason, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            var interview = application?.Interviews.FirstOrDefault(item => item.Id.Value == interviewId);
            if (interview is null) return Result<InterviewResponse>.Failure(Error.NotFound("Interview not found"));
            interview.Cancel(reason);
            await _applicationRepository.UpdateAsync(application!, ct);
            return Result<InterviewResponse>.Success(MapToInterviewResponse(interview));
        }

        public async Task<Result> DeleteInterviewAsync(Guid applicationId, Guid interviewId, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            var interview = application?.Interviews.FirstOrDefault(item => item.Id.Value == interviewId);
            if (interview is null) return Result.Failure(Error.NotFound("Interview not found"));
            application!.RemoveInterview(interview);
            await _applicationRepository.UpdateAsync(application, ct);
            return Result.Success();
        }

        public async Task<Result<ApplicationResponse>> UpdateAsync(Guid applicationId, UpdateJobApplicationRequest request, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            if (application is null)
                return Result<ApplicationResponse>.Failure(Error.NotFound("Application not found"));
            if (request is null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Application details are required"));
            if (request.JobTitle is null && request.JobDescription is null && request.SalaryExpectation is null &&
                request.SalaryCurrency is null && request.PostedSalaryAmount is null && request.SourceType is null &&
                request.SourceUrl is null && request.ReferralName is null && request.WorkType is null &&
                request.AppliedDate is null && request.Notes is null && request.Location is null &&
                request.EmploymentType is null && !request.ClearEmploymentType)
                return Result<ApplicationResponse>.Failure(Error.Invalid("At least one field is required"));

            if (request.JobTitle is not null && string.IsNullOrWhiteSpace(request.JobTitle))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Job title cannot be empty"));
            if (request.SalaryCurrency is not null && string.IsNullOrWhiteSpace(request.SalaryCurrency))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Salary currency cannot be empty"));
            if (!ValidSalary(request.SalaryExpectation) || !ValidSalary(request.PostedSalaryAmount))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Salary must be non-negative and fit two decimal places"));
            if (request.AppliedDate == default(DateTime))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Applied date is invalid"));
            if (request.AppliedDate is not null && application.Status == ApplicationStatus.Wishlist &&
                !application.History.Any(change => change.ToStatus == ApplicationStatus.Applied))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Mark the application as Applied before setting its application date"));
            if (request.Location is { } requestedLocation && !requestedLocation.IsRemote &&
                string.IsNullOrWhiteSpace(requestedLocation.City))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Application location city is required unless remote"));
            if (request.EmploymentType is { } requestedEmploymentType && !Enum.IsDefined(requestedEmploymentType))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid employment type"));
            if (request.ClearEmploymentType && request.EmploymentType is not null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Choose an employment type or clear it"));

            SourceType? sourceType = null;
            if (request.SourceType is not null)
            {
                if (!Enum.TryParse<SourceType>(request.SourceType, true, out var parsed) || !Enum.IsDefined(parsed))
                    return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid source type"));
                sourceType = parsed;
            }
            WorkType? workType = null;
            if (request.WorkType is not null)
            {
                if (!Enum.TryParse<WorkType>(request.WorkType, true, out var parsed) || !Enum.IsDefined(parsed))
                    return Result<ApplicationResponse>.Failure(Error.Invalid("Invalid work type"));
                workType = parsed;
            }

            if (request.SalaryCurrency is not null && request.SalaryExpectation is null && request.PostedSalaryAmount is null &&
                application.SalaryExpectation is null && application.PostedSalaryRange is null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("There is no salary to update"));

            if (request.JobTitle is not null) application.UpdateJobTitle(request.JobTitle);
            if (request.JobDescription is not null) application.SetJobDescription(EmptyToNull(request.JobDescription));
            if (request.Notes is not null) application.SetNotes(EmptyToNull(request.Notes));
            if (request.Location is { } location) application.SetLocation(location);
            if (request.ClearEmploymentType) application.SetEmploymentType(null);
            else if (request.EmploymentType is { } employmentType) application.SetEmploymentType(employmentType);
            if (request.AppliedDate is { } appliedDate) application.SetAppliedDate(appliedDate);
            if (workType is { } selectedWorkType) application.SetWorkType(selectedWorkType);

            if (request.SourceType is not null || request.SourceUrl is not null || request.ReferralName is not null)
            {
                var selectedType = sourceType ?? application.Source.Type;
                var typeChanged = selectedType != application.Source.Type;
                var url = request.SourceUrl is not null ? EmptyToNull(request.SourceUrl) : typeChanged ? null : application.Source.Url;
                var referral = request.ReferralName is not null ? EmptyToNull(request.ReferralName) : typeChanged ? null : application.Source.ReferralContactName;
                var source = selectedType switch
                {
                    SourceType.LinkedIn => ApplicationSource.LinkedIn(url ?? ""),
                    SourceType.Referral => ApplicationSource.Referral(referral ?? ""),
                    _ => new ApplicationSource { Type = selectedType, Url = url, ReferralContactName = referral }
                };
                application.SetSource(source);
            }

            var currency = request.SalaryCurrency?.Trim();
            if (request.SalaryExpectation is { } expectation)
                application.SetSalaryExpectation(expectation == 0 ? null : new Money(expectation, currency ?? application.SalaryExpectation?.Currency ?? "PHP"));
            else if (currency is not null && application.SalaryExpectation is { } existingExpectation)
                application.SetSalaryExpectation(new Money(existingExpectation.Amount, currency));

            if (request.PostedSalaryAmount is { } posted)
                application.UpdatePostedSalaryRange(posted == 0 ? null : new Money(posted, currency ?? application.PostedSalaryRange?.Currency ?? "USD"));
            else if (currency is not null && application.PostedSalaryRange is { } existingPosted)
                application.UpdatePostedSalaryRange(new Money(existingPosted.Amount, currency));

            await _applicationRepository.UpdateAsync(application, ct);
            var company = await _companyRepository.GetByIdAsync(application.CompanyId, ct);
            return Result<ApplicationResponse>.Success(MapToResponse(application, company));
        }

        public async Task<Result<ApplicationResponse>> MoveStatusAsync(Guid applicationId, MoveStatusRequest request, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            if (application is null)
                return Result<ApplicationResponse>.Failure(Error.NotFound("Application not found"));
            if (request?.NewStatus is not { } newStatus || !Enum.IsDefined(newStatus))
                return Result<ApplicationResponse>.Failure(Error.Invalid("A supported application status is required"));
            if (request.ClosureReason is { } selectedReason && !Enum.IsDefined(selectedReason))
                return Result<ApplicationResponse>.Failure(Error.Invalid("A supported closure reason is required"));
            if (newStatus != ApplicationStatus.Closed && request.ClosureReason is not null)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Closure reason is only valid for Closed applications"));
            if (request.AppliedDate is not null && newStatus != ApplicationStatus.Applied)
                return Result<ApplicationResponse>.Failure(Error.Invalid("Applied date is only valid when moving to Applied"));
            if (request.AppliedDate == default(DateTime))
                return Result<ApplicationResponse>.Failure(Error.Invalid("Applied date is invalid"));

            if (application.Status == ApplicationStatus.Wishlist && newStatus == ApplicationStatus.Applied &&
                !application.History.Any(change => change.ToStatus == ApplicationStatus.Applied))
                application.Apply(request.AppliedDate ?? application.AppliedDate ?? DateTime.UtcNow);
            else
            {
                if (newStatus == ApplicationStatus.Applied && (application.AppliedDate is null || request.AppliedDate is not null))
                    application.SetAppliedDate(request.AppliedDate ?? DateTime.UtcNow);
                application.MoveToStatus(newStatus, request.Reason, request.ClosureReason);
            }

            await _applicationRepository.UpdateWithStatusChangeAsync(application, application.History.Last(), ct);
            var company = await _companyRepository.GetByIdAsync(application.CompanyId, ct);
            return Result<ApplicationResponse>.Success(MapToResponse(application, company));
        }

        public async Task<Result> DeleteAsync(Guid applicationId, CancellationToken ct = default)
        {
            var application = await OwnedApplicationAsync(applicationId, ct);
            if (application is null)
                return Result.Failure(Error.NotFound("Application not found"));
            var linkedDocuments = await _documentRepository.GetByApplicationIdAsync(application.Id, ct);
            if (linkedDocuments.Count > 0)
                return Result.Failure(Error.Conflict("Remove linked documents before deleting this application"));
            await _applicationRepository.DeleteAsync(application, ct);
            return Result.Success();
        }

        private async Task<JobApplication?> OwnedApplicationAsync(Guid applicationId, CancellationToken ct)
        {
            if (_currentUser.UserId is null) return null;
            var application = await _applicationRepository.GetByIdAsync(new ApplicationId(applicationId), ct);
            return application?.UserId == _currentUser.UserId ? application : null;
        }

        private static bool ValidSalary(decimal? amount) => amount is null ||
            (amount >= 0 && amount <= 9999999999999999.99m && decimal.Round(amount.Value, 2) == amount);

        private static Error? ValidateInterview(ScheduleInterviewRequest request)
        {
            if (!Enum.IsDefined(request.Type)) return Error.Invalid("Choose a supported interview type");
            if (request.DurationMinutes is < 1 or >= 1440) return Error.Invalid("Interview duration must be between 1 and 1,439 minutes");
            if (request.ScheduledAt.Kind != DateTimeKind.Utc || request.ScheduledAt <= DateTime.UtcNow)
                return Error.Invalid("Choose a future interview date and time in UTC");
            if ((request.InterviewerRole is not null || request.InterviewerEmail is not null) && string.IsNullOrWhiteSpace(request.InterviewerName))
                return Error.Invalid("Interviewer name is required when adding contact details");
            if (request.InterviewerEmail is { } email && (!System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email))
                return Error.Invalid("Enter a valid interviewer email");
            return null;
        }

        private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
                ClosureReason: application.ClosureReason,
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
                IsArchived: application.IsArchived,
                Location: application.Location,
                EmploymentType: application.EmploymentType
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
                InterviewerName: interview.Interviewer?.Name,
                DurationMinutes: (int)interview.Duration.TotalMinutes,
                Notes: interview.Notes,
                Rating: interview.Rating,
                InterviewerRole: interview.Interviewer?.Role,
                InterviewerEmail: interview.Interviewer?.Email
            );
        }
    }
}
