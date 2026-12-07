using JobHunting.Domain;
using JobHunting.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Application.Dtos.Responses
{
    public record ApplicationResponse(
        Guid Id,
        string CompanyName,
        string JobTitle,
        string? JobDescription,
        Money? SalaryExpectation,
        Money? PostedSalaryRange,
        ApplicationSource Source,
        WorkType WorkType,
        ApplicationStatus Status,
        ApplicationClosureReason? ClosureReason,
        DateTime? AppliedDate,
        DateTime CreatedAt,
        IReadOnlyList<InterviewResponse> Interviews,
        string? CompanyIndustry = null,
        string? CompanySize = null,
        string? CompanyLocation = null,
        string? Notes = null,
        bool IsArchived = false,
        Location? Location = null,
        EmploymentType? EmploymentType = null
    );

    public record InterviewResponse(
        Guid Id,
        int RoundNumber,
        InterviewType Type,
        DateTime ScheduledAt,
        InterviewStatus Status,
        string? InterviewerName,
        int DurationMinutes,
        string? Notes,
        int? Rating,
        string? InterviewerRole,
        string? InterviewerEmail
    );
}
