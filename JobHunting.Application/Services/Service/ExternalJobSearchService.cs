using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;

namespace JobHunting.Application.Services.Service;

public sealed class ExternalJobSearchService(IExternalJobProvider provider)
{
    public async Task<Result<ExternalJobSearchResponse>> SearchAsync(ExternalJobSearchRequest request, CancellationToken ct)
    {
        var type = request.OpportunityType?.Trim().ToLowerInvariant();
        if (type is not ("all" or "jobs" or "internships") || request.Page is < 1 or > 100 ||
            request.PageSize is < 1 or > 20 || request.RoleIndex < 0 ||
            request.Roles is { Count: > 8 } ||
            new[] { request.Course, request.Industry, request.Keywords, request.Location }
                .Any(x => x?.Length > 120 || x?.Any(char.IsControl) == true) ||
            request.Roles?.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 120 || x.Any(char.IsControl)) == true)
            return Result<ExternalJobSearchResponse>.Failure(Error.Invalid("Invalid external search criteria or pagination"));

        var roles = request.Roles is { Count: > 0 }
            ? request.Roles.Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : CourseRoleSuggestions.For(request.Course);
        if (roles.Length == 0 && !string.IsNullOrWhiteSpace(request.Course))
            roles = [request.Course.Trim()];
        if (request.RoleIndex >= roles.Length && (roles.Length > 0 || request.RoleIndex != 0))
            return Result<ExternalJobSearchResponse>.Failure(Error.Invalid("RoleIndex is outside the available roles"));

        var baseQuery = !string.IsNullOrWhiteSpace(request.Keywords) ? request.Keywords.Trim()
            : roles.Length > 0 ? roles[request.RoleIndex]
            : !string.IsNullOrWhiteSpace(request.Industry) ? request.Industry.Trim()
            : type == "internships" ? "internship" : "jobs";
        if (!string.IsNullOrWhiteSpace(request.Industry) &&
            !baseQuery.Contains(request.Industry.Trim(), StringComparison.OrdinalIgnoreCase))
            baseQuery = $"{baseQuery} {request.Industry.Trim()}";
        var query = type == "internships" && !baseQuery.Contains("intern", StringComparison.OrdinalIgnoreCase) &&
            !baseQuery.Contains("ojt", StringComparison.OrdinalIgnoreCase)
            ? $"{baseQuery} internship" : baseQuery;
        if (query.Length > 160)
            return Result<ExternalJobSearchResponse>.Failure(Error.Invalid("Search keywords are too long"));
        var location = string.IsNullOrWhiteSpace(request.Location) ? "Philippines" : request.Location.Trim();

        try
        {
            var (total, jobs) = await provider.SearchAsync(
                new ExternalProviderQuery(query, location, request.Page, request.PageSize), ct);
            var distinctJobs = jobs.DistinctBy(x => (x.Provider, x.Id)).ToArray();
            return Result<ExternalJobSearchResponse>.Success(new ExternalJobSearchResponse(
                query, type!, location, false, request.RoleIndex, roles, request.Page, request.PageSize, total, distinctJobs));
        }
        catch (ExternalProviderException ex)
        {
            var error = ex.Failure switch
            {
                ExternalProviderFailure.RateLimited => Error.Invalid("Job search is temporarily at its request limit. Try again later.", "provider_rate_limited"),
                ExternalProviderFailure.Configuration => Error.InternalServerError("External job search is not configured.", "provider_configuration"),
                _ => Error.InternalServerError("External job search is temporarily unavailable.", "provider_unavailable")
            };
            return Result<ExternalJobSearchResponse>.Failure(error);
        }
    }
}

internal static class CourseRoleSuggestions
{
    public static string[] For(string? course)
    {
        var name = course?.Trim().ToLowerInvariant();
        if (name is null) return [];
        if (name.Contains("information technology") || name.Contains("computer science") || name == "it")
            return ["Software Developer", "Backend Developer", "QA", "IT Support", "Data Analyst"];
        if (name.Contains("account")) return ["Accounting", "Bookkeeping", "Audit"];
        if (name.Contains("marketing")) return ["Marketing", "Digital Marketing", "Content Marketing"];
        if (name.Contains("business")) return ["Business Analyst", "Operations", "Sales"];
        return [];
    }
}
