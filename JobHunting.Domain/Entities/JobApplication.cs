using JobHunting.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Text;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.DomainEvents;
using JobHunting.Domain.Exceptions;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Domain.Entities
{
    // Domain/Entities/JobApplication.cs
    public class JobApplication : AggregateRoot<ApplicationId>
    {
        public string UserId { get; private set; }
        public CompanyId CompanyId { get; private set; }
        public Location? Location { get; private set; }
        public string JobTitle { get; private set; }
        public string? JobDescription { get; private set; }
        public Money? SalaryExpectation { get; private set; }
        public Money? PostedSalaryRange { get; private set; }
        public DateTime? AppliedDate { get; private set; }
        public ApplicationSource Source { get; private set; }
        public WorkType WorkType { get; private set; }
        public EmploymentType? EmploymentType { get; private set; }
        public ApplicationStatus Status { get; private set; }
        public ApplicationClosureReason? ClosureReason { get; private set; }
        public string? Notes { get; private set; }
        public bool IsArchived { get; private set; }
        public DateTime CreatedAt { get; private set; }
        private readonly List<Interview> _interviews = new();
        public IReadOnlyCollection<Interview> Interviews => _interviews.AsReadOnly();

        private readonly List<StatusChange> _history = new();
        public IReadOnlyCollection<StatusChange> History => _history.AsReadOnly();

        public Offer? Offer { get; private set; }

        private JobApplication() { } // EF Core

        public static JobApplication Create(
            string userId,
            CompanyId companyId,
            string jobTitle,
            string? JobDescription,
            ApplicationSource source,
            Money? salaryExpectation = null,
            WorkType workType = WorkType.Hybrid)
        {
            var application = new JobApplication
            {
                Id = ApplicationId.New(),
                UserId = userId,
                CompanyId = companyId,
                JobDescription = JobDescription,
                JobTitle = jobTitle,
                Source = source,
                SalaryExpectation = salaryExpectation,
                WorkType = workType,
                Status = ApplicationStatus.Wishlist, // Default before applied
                AppliedDate = null,
                CreatedAt = DateTime.UtcNow
            };

            application.AddDomainEvent(new ApplicationCreatedEvent(application.Id));
            return application;
        }

        public void Apply(DateTime appliedDate)
        {
            if (Status != ApplicationStatus.Wishlist)
                throw new DomainException("Can only apply from Wishlist status");

            var oldStatus = Status;
            Status = ApplicationStatus.Applied;
            AppliedDate = appliedDate;

            _history.Add(new StatusChange(Id, oldStatus, Status, "Application submitted"));
            AddDomainEvent(new StatusChangedEvent(Id, oldStatus, Status));
        }

        public void SetPostedSalaryRange(Money range) => PostedSalaryRange = range;

        public void UpdateJobTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Job title is required");
            JobTitle = title.Trim();
        }

        public void SetJobDescription(string? description) => JobDescription = description;
        public void SetSalaryExpectation(Money? salary) => SalaryExpectation = salary;
        public void UpdatePostedSalaryRange(Money? salary) => PostedSalaryRange = salary;
        public void SetSource(ApplicationSource source) => Source = source;
        public void SetWorkType(WorkType workType) => WorkType = workType;
        public void SetEmploymentType(EmploymentType? employmentType)
        {
            if (employmentType is { } value && !Enum.IsDefined(value))
                throw new DomainException("Unsupported employment type");
            EmploymentType = employmentType;
        }
        public void SetAppliedDate(DateTime appliedDate) => AppliedDate = appliedDate;
        public void SetNotes(string? notes) => Notes = notes;
        public void SetLocation(Location location) => Location = location;

        public void MoveToStatus(ApplicationStatus newStatus, string? reason = null, ApplicationClosureReason? closureReason = null)
        {
            if (!Enum.IsDefined(newStatus))
                throw new DomainException($"Unsupported application status: {newStatus}");
            if (closureReason is { } selectedReason && !Enum.IsDefined(selectedReason))
                throw new DomainException("Unsupported closure reason");
            if (newStatus != ApplicationStatus.Closed && closureReason is not null)
                throw new DomainException("Closure reason is only valid for Closed applications");
            if (Status == newStatus && ClosureReason == closureReason)
                throw new DomainException($"Application is already {newStatus}");

            var oldStatus = Status;
            var oldClosureReason = ClosureReason;
            Status = newStatus;
            ClosureReason = closureReason;

            _history.Add(new StatusChange(Id, oldStatus, newStatus, reason, oldClosureReason, closureReason));
            AddDomainEvent(new StatusChangedEvent(Id, oldStatus, newStatus));
        }

        public Interview ScheduleInterview(
            InterviewType type,
            DateTime scheduledAt,
            TimeSpan duration,
            ContactInfo? interviewer = null)
        {
            var roundNumber = _interviews.Count + 1;
            var interview = Interview.Create(Id, roundNumber, type, scheduledAt, duration, interviewer);
            _interviews.Add(interview);

            AddDomainEvent(new InterviewScheduledEvent(Id, interview.Id, scheduledAt));
            return interview;
        }

        public void RemoveInterview(Interview interview) => _interviews.Remove(interview);

        public void AddOffer(Offer offer)
        {
            if (Offer is not null)
                throw new DomainException("Application already has an offer");

            Offer = offer;
            if (Status != ApplicationStatus.Offer)
                MoveToStatus(ApplicationStatus.Offer, "Offer received");
        }

        public void Archive()
        {
            IsArchived = true;
        }

    }
}
