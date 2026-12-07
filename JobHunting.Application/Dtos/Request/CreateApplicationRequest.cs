using JobHunting.Domain;
using System;
using JobHunting.Domain.ValueObjects;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Application.Dtos.Request
{
    public record CreateApplicationRequest(
        string JobTitle,
        string? JobDescription,
        decimal? SalaryExpectation,
        string? SalaryCurrency,
        string SourceType,     
        string? SourceUrl,
        string? ReferralName,
        string WorkType,
        decimal? PostedSalaryAmount = null,
        DateTime? AppliedDate = null,
        string? Status = null,
        ApplicationClosureReason? ClosureReason = null,
        EmploymentType? EmploymentType = null,
        Location? Location = null
    );
}
