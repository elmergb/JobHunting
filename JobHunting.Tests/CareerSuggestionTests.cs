using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Service;

namespace JobHunting.Tests;

public sealed class CareerSuggestionTests
{
    private readonly CareerSuggestionService _service = new();

    [Fact]
    public void CatalogSupportsAliasesAndKeepsExistingCourseRoleIndices()
    {
        var canonical = _service.GetSuggestions(new CareerSuggestionQuery { Course = "Information Technology" }).Value!;
        foreach (var alias in new[] { "BSIT", "IT", "BS in Information Technology" })
            Assert.Equal(canonical.SuggestedRoles,
                _service.GetSuggestions(new CareerSuggestionQuery { Course = alias }).Value!.SuggestedRoles);
        Assert.Equal("QA", canonical.SuggestedRoles[2]);
        Assert.Contains("Frontend Developer", canonical.SuggestedRoles);
        Assert.Contains("QA Tester", canonical.SuggestedRoles);
        Assert.Equal(canonical.SuggestedRoles,
            _service.GetSuggestions(new CareerSuggestionQuery { Course = "BSIT" }).Value!.SuggestedRoles);

        Assert.Equal("Software Developer", _service.GetSuggestions(
            new CareerSuggestionQuery { Course = "BSCS" }).Value!.SuggestedRoles[0]);
        Assert.Contains("Accounting Assistant", _service.GetSuggestions(
            new CareerSuggestionQuery { Course = "Accountancy" }).Value!.SuggestedRoles);
        Assert.Contains("Staff Nurse", _service.GetSuggestions(
            new CareerSuggestionQuery { Course = "Nursing" }).Value!.SuggestedRoles);
    }

    [Fact]
    public void MultipleFieldsDeduplicateInSelectedOrderWithoutCappingAvailableSuggestions()
    {
        var result = _service.GetSuggestions(new CareerSuggestionQuery
        {
            Course = "BSIT", Industries = ["Technology", "Finance", "Healthcare"]
        }).Value!;
        Assert.Equal("Software Developer", result.SuggestedRoles[0]);
        Assert.Contains("Financial Analyst", result.SuggestedRoles);
        Assert.Contains("Staff Nurse", result.SuggestedRoles);
        Assert.True(result.SuggestedRoles.Count > 8);
        Assert.Equal(result.SuggestedRoles.Count,
            result.SuggestedRoles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(result.SuggestedRoles, _service.GetSuggestions(new CareerSuggestionQuery
        {
            Course = "BSIT", Industries = ["Technology", "Finance", "Healthcare"]
        }).Value!.SuggestedRoles);
        var industryOnly = _service.GetSuggestions(new CareerSuggestionQuery
            { Industries = ["Health Care", "Hospitality"] }).Value!.SuggestedRoles;
        Assert.Equal("Staff Nurse", industryOnly[0]);
        Assert.Contains("Front Desk Associate", industryOnly);
    }

    [Fact]
    public void UnknownInputsRemainValidAndCustomRolesComeFirst()
    {
        var empty = _service.GetSuggestions(new CareerSuggestionQuery()).Value!;
        Assert.Empty(empty.SuggestedRoles);
        Assert.Contains(empty.Courses, option => option.Name == "Computer Science");
        Assert.Contains(empty.Industries, option => option.Name == "Hospitality");
        Assert.Empty(_service.GetSuggestions(new CareerSuggestionQuery
            { Course = "Custom Course", Industries = ["Custom Industry"] }).Value!.SuggestedRoles);
        var custom = _service.GetSuggestions(new CareerSuggestionQuery
        {
            Course = "IT", Roles = ["Product Designer", "software developer"]
        }).Value!.SuggestedRoles;
        Assert.Equal("Product Designer", custom[0]);
        Assert.Equal("software developer", custom[1]);
        Assert.Equal(1, custom.Count(role => role.Equals("Software Developer", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void CriteriaRespectPreferenceBoundsWithoutLimitingCatalog()
    {
        Assert.True(_service.GetSuggestions(new CareerSuggestionQuery
            { Industries = Enumerable.Repeat("Finance", 9).ToArray() }).IsFailure);
        Assert.True(_service.GetSuggestions(new CareerSuggestionQuery
            { Roles = [new string('x', 121)] }).IsFailure);
        Assert.True(_service.GetSuggestions(new CareerSuggestionQuery
            { Industries = [" "] }).IsFailure);
        Assert.True(_service.GetSuggestions(new CareerSuggestionQuery
            { Course = "Bad\nCourse" }).IsFailure);
    }
}
