namespace JobHunting.Application.Dtos.Request;

public sealed class CareerSuggestionQuery
{
    public string? Course { get; set; }
    public string[]? Industries { get; set; }
    public string[]? Roles { get; set; }
}
