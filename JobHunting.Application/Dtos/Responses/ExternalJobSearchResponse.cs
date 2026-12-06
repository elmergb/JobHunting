namespace JobHunting.Application.Dtos.Responses;

public sealed record ExternalJobResult(string Id, string Provider, string Title, string? Company,
    string? Location, string? Snippet, string? SalaryText, string? Source,
    string? EmploymentTypeText, string Link, string? UpdatedText);

// TotalCount is the provider's count for Query, before duplicate IDs on this page are removed.
public sealed record ExternalJobSearchResponse(string Query, string OpportunityType, string Location,
    bool ExactOpportunityTypeFilterApplied, int RoleIndex, IReadOnlyList<string> AvailableRoles, int Page, int PageSize,
    long TotalCount, IReadOnlyList<ExternalJobResult> Jobs);
