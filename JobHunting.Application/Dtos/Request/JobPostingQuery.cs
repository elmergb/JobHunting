using JobHunting.Domain;

namespace JobHunting.Application.Dtos.Request;

public sealed record JobPostingQuery(string? Keyword = null, EmploymentType? EmploymentType = null,
    string? Industry = null, string? Category = null, string? Location = null, WorkType? WorkType = null,
    bool? Available = null, string Sort = "newest", int Page = 1, int PageSize = 20);
