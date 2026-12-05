using JobHunting.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Text;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Domain.Entities
{
    public class Interview : Entity<InterviewId>
    {
        public ApplicationId ApplicationId { get; private set; }
        public int RoundNumber { get; private set; }
        public InterviewType Type { get; private set; }
        public DateTime ScheduledAt { get; private set; }
        public DateTime EndAt { get; private set; }
        public TimeSpan Duration { get; private set; }
        public ContactInfo? Interviewer { get; private set; }
        public InterviewStatus Status { get; private set; }
        public string? Notes { get; private set; }
        public int? Rating { get; private set; } 

        private Interview() { }

        public static Interview Create(
            ApplicationId applicationId,
            int roundNumber,
            InterviewType type,
            DateTime scheduledAt,
            TimeSpan duration,
            ContactInfo? interviewer)
        {
            if (scheduledAt < DateTime.UtcNow.AddMinutes(-1))
                throw new DomainException("Interview cannot be scheduled in the past");
            if (duration <= TimeSpan.Zero || duration >= TimeSpan.FromDays(1))
                throw new DomainException("Interview duration must be between 1 minute and 24 hours");

            return new Interview
            {
                Id = InterviewId.New(),
                ApplicationId = applicationId,
                RoundNumber = roundNumber,
                Type = type,
                ScheduledAt = scheduledAt,
                EndAt = scheduledAt + duration,
                Duration = duration,
                Interviewer = interviewer,
                Status = InterviewStatus.Scheduled
            };
        }

        public void Complete(string? notes, int? rating)
        {
            if (rating is < 1 or > 5)
                throw new DomainException("Rating must be between 1 and 5");

            Status = InterviewStatus.Completed;
            Notes = notes;
            Rating = rating;
        }

        public void Reschedule(InterviewType type, DateTime scheduledAt, TimeSpan duration, ContactInfo? interviewer)
        {
            if (scheduledAt <= DateTime.UtcNow) throw new DomainException("Interview must be scheduled in the future");
            if (duration <= TimeSpan.Zero || duration >= TimeSpan.FromDays(1))
                throw new DomainException("Interview duration must be between 1 minute and 24 hours");
            ScheduledAt = scheduledAt;
            EndAt = scheduledAt + duration;
            Duration = duration;
            Type = type;
            Interviewer = interviewer;
            Status = InterviewStatus.Scheduled;
        }

        public void Cancel(string reason)
        {
            Status = InterviewStatus.Cancelled;
            Notes = reason;
        }
    }

}
