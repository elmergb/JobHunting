using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;

namespace JobHunting.Application.Services.Service;

public sealed class CareerSuggestionService : ICareerSuggestionService
{
    public Result<CareerSuggestionsResponse> GetSuggestions(CareerSuggestionQuery query)
    {
        if (query is null || !ValidText(query.Course) || !ValidSelection(query.Industries) ||
            !ValidSelection(query.Roles))
            return Result<CareerSuggestionsResponse>.Failure(Error.Invalid("Invalid career suggestion criteria"));

        return Result<CareerSuggestionsResponse>.Success(new CareerSuggestionsResponse(
            CareerSuggestionCatalog.Courses.Select(ToOption).ToArray(),
            CareerSuggestionCatalog.Industries.Select(ToOption).ToArray(),
            SuggestRoles(query.Course, query.Industries, query.Roles)));
    }

    public IReadOnlyList<string> SuggestRoles(string? course, IReadOnlyList<string>? industries,
        IReadOnlyList<string>? customRoles = null)
    {
        var roles = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Append(IEnumerable<string> values)
        {
            foreach (var value in values)
            {
                var trimmed = value.Trim();
                if (trimmed.Length > 0 && seen.Add(trimmed)) roles.Add(trimmed);
            }
        }

        Append(customRoles ?? []);
        if (Find(CareerSuggestionCatalog.Courses, course, allowCourseNameWithinInput: true) is { } matchedCourse)
            Append(matchedCourse.Roles);
        foreach (var industry in industries ?? [])
            if (Find(CareerSuggestionCatalog.Industries, industry) is { } matchedIndustry)
                Append(matchedIndustry.Roles);
        return roles;
    }

    private static CareerSuggestionOption ToOption(CareerSuggestionCatalog.Entry value) =>
        new(value.Name, value.Aliases.ToArray());

    private static CareerSuggestionCatalog.Entry? Find(IEnumerable<CareerSuggestionCatalog.Entry> entries,
        string? value, bool allowCourseNameWithinInput = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var key = Normalize(value);
        return entries.FirstOrDefault(entry => Normalize(entry.Name) == key ||
            allowCourseNameWithinInput && key.Contains(Normalize(entry.Name), StringComparison.Ordinal) ||
            entry.Aliases.Any(alias => Normalize(alias) == key));
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static bool ValidSelection(IReadOnlyList<string>? values) =>
        values is null || values.Count <= 8 && values.All(value =>
            !string.IsNullOrWhiteSpace(value) && ValidText(value));

    private static bool ValidText(string? value) =>
        value is null || value.Length <= 120 && !value.Any(char.IsControl);
}
