using JobHunting.Domain.ValueObjects;
using JobHunting.Domain;

namespace JobHunting.Application.Dtos.Request;

// Null means omitted. Empty text clears optional text fields; zero clears a salary amount.
public sealed record UpdateJobApplicationRequest(
    string? JobTitle = null,
    string? JobDescription = null,
    decimal? SalaryExpectation = null,
    string? SalaryCurrency = null,
    decimal? PostedSalaryAmount = null,
    string? SourceType = null,
    string? SourceUrl = null,
    string? ReferralName = null,
    string? WorkType = null,
    DateTime? AppliedDate = null,
    string? Notes = null,
    Location? Location = null,
    EmploymentType? EmploymentType = null,
    bool ClearEmploymentType = false);
