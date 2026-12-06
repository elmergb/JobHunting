namespace JobHunting.Application.Dtos.Request;

public sealed record ExternalJobSearchRequest(
    string OpportunityType = "all",
    string? Course = null,
    string? Industry = null,
    IReadOnlyList<string>? Roles = null,
    int RoleIndex = 0,
    string? Keywords = null,
    string? Location = null,
    int Page = 1,
    int PageSize = 10);
