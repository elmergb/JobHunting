namespace JobHunting.Application.Dtos.Responses;

public sealed record CareerSuggestionOption(string Name, IReadOnlyList<string> Aliases);

public sealed record CareerSuggestionsResponse(
    IReadOnlyList<CareerSuggestionOption> Courses,
    IReadOnlyList<CareerSuggestionOption> Industries,
    IReadOnlyList<string> SuggestedRoles);
