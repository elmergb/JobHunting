using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Domain
{
    public enum EmploymentType { Unspecified, FullTime, PartTime, Internship, Contract, Temporary, Freelance, Apprenticeship }
    public enum OnboardingStatus { Pending, Completed, Skipped }
    public enum CareerGoal { Internship, FirstJob, CareerChange, Exploring }
    public enum ExperienceLevel { Student, FreshGraduate, EntryLevel, MidLevel, SeniorLevel }
    public enum PostingAvailability { Published, Closed }
    public enum CompensationKind { Undisclosed, Paid, Unpaid }
    public enum CompensationPeriod { Hour, Day, Week, Month, Year, OneTime }
    public enum ApplicationStatus
    {
        Wishlist,
        Applied,
        Interview,
        Offer,
        Closed
    }

    public enum ApplicationClosureReason { Accepted, Declined, Rejected, Withdrawn }

    public enum InterviewType
    {
        PhoneScreen,
        TechnicalCoding,
        SystemDesign,
        Behavioral,
        TakeHome,
        Onsite,
        FinalRound
    }

    public enum InterviewStatus
    {
        Scheduled,
        Completed,
        Cancelled,
        NoShow
    }

    public enum WorkType
    {
        Remote,
        Hybrid,
        Onsite
    }

    public enum SourceType
    {
        LinkedIn,
        CompanyWebsite,
        Referral,
        Recruiter,
        JobBoard,
        Other
    }

    public enum CompanySize
    {
        Startup,      // 1-50
        Small,        // 51-200
        Medium,       // 201-1000
        Large,        // 1001-10000
        Enterprise    // 10000+
    }

    public enum OfferStatus
    {
        Pending,
        Negotiating,
        Accepted,
        Declined,
        Expired
    }
}
