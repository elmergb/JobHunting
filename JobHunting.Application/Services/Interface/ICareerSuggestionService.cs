using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;

namespace JobHunting.Application.Services.Interface;

public interface ICareerSuggestionService
{
    Result<CareerSuggestionsResponse> GetSuggestions(CareerSuggestionQuery query);
    IReadOnlyList<string> SuggestRoles(string? course, IReadOnlyList<string>? industries,
        IReadOnlyList<string>? customRoles = null);
}
