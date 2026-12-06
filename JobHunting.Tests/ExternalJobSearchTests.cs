using System.Net;
using System.Text;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Infrastructure.ExternalJobs;
using Microsoft.Extensions.Configuration;

namespace JobHunting.Tests;

public sealed class ExternalJobSearchTests
{
    [Fact]
    public async Task CourseRolesChooseOneProviderQueryAndPreserveProviderTotal()
    {
        var provider = new StubProvider { Jobs =
        [
            new("-9223372036854775808", "jooble-ph", "QA Intern", null, null, null, null, null, null, "https://ph.jooble.org/jdp/1", null),
            new("-9223372036854775808", "jooble-ph", "QA Intern", null, null, null, null, null, null, "https://ph.jooble.org/jdp/1", null)
        ] };
        var service = new ExternalJobSearchService(provider, new CareerSuggestionService());
        var result = await service.SearchAsync(new ExternalJobSearchRequest(
            OpportunityType: "internships", Course: "Information Technology", RoleIndex: 2,
            Location: "Manila", Page: 2), default);
        Assert.True(result.IsSuccess);
        Assert.Equal("QA internship", provider.LastQuery!.Keywords);
        Assert.Equal(2, provider.LastQuery.Page);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(50, result.Value!.TotalCount);
        Assert.False(result.Value.ExactOpportunityTypeFilterApplied);
        Assert.Single(result.Value.Jobs);
        Assert.Equal(7, result.Value.AvailableRoles.Count);
    }

    [Fact]
    public async Task CustomKeywordsGeneralDiscoveryAndInvalidPaging()
    {
        var provider = new StubProvider();
        var service = new ExternalJobSearchService(provider, new CareerSuggestionService());
        var custom = await service.SearchAsync(new ExternalJobSearchRequest(
            OpportunityType: "jobs", Keywords: "Civil Engineer", Industry: "Construction"), default);
        Assert.Equal("Civil Engineer Construction", custom.Value!.Query);
        var general = await service.SearchAsync(new ExternalJobSearchRequest(), default);
        Assert.Equal("jobs", general.Value!.Query);
        Assert.Equal("Philippines", general.Value.Location);
        var invalid = await service.SearchAsync(new ExternalJobSearchRequest(PageSize: 21), default);
        Assert.True(invalid.IsFailure);
        Assert.Equal(2, provider.CallCount);
    }

    [Fact]
    public async Task SuggestionLookupDoesNotSearchProviderAndAliasKeepsRoleIndex()
    {
        var provider = new StubProvider();
        var suggestions = new CareerSuggestionService();
        var catalog = suggestions.GetSuggestions(new CareerSuggestionQuery
            { Course = "BSIT", Industries = ["Technology", "Finance"] });
        Assert.True(catalog.IsSuccess);
        Assert.Equal(0, provider.CallCount);

        var search = new ExternalJobSearchService(provider, suggestions);
        var result = await search.SearchAsync(new ExternalJobSearchRequest(
            Course: "BSIT", Industry: "Technology", RoleIndex: 2, OpportunityType: "internships"), default);
        Assert.Equal("QA Technology internship", result.Value!.Query);
        Assert.Equal("QA", result.Value.AvailableRoles[2]);
        Assert.Equal(1, provider.CallCount);

        var custom = await search.SearchAsync(new ExternalJobSearchRequest(
            Course: "BSIT", Roles: ["Custom Role", "QA Tester"], RoleIndex: 1,
            Keywords: "Manual search"), default);
        Assert.Equal("Manual search", custom.Value!.Query);
        Assert.Equal(["Custom Role", "QA Tester"], custom.Value.AvailableRoles);
        Assert.Equal(2, provider.CallCount);
    }

    [Fact]
    public void BudgetStopsAfterOneHundredRequests()
    {
        var budget = new JoobleRequestBudget(TimeProvider.System);
        for (var i = 0; i < 100; i++) Assert.True(budget.TryReserve());
        Assert.False(budget.TryReserve());
    }

    [Fact]
    public async Task JoobleNormalizesIdsAndHtmlWithoutInventingMissingValues()
    {
        string? sentBody = null;
        var json = """{"totalCount":2,"jobs":[{"id":9223372036854775807,"title":"Developer","link":"https://ph.jooble.org/jdp/1","snippet":"<b>Hello</b> &amp; welcome<script>bad()</script>","salary":""},{"id":-9223372036854775808,"title":"Intern","link":"https://ph.jooble.org/jdp/2","type":"OJT"}]}""";
        var handler = new StubHandler(request =>
        {
            sentBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        });
        var provider = CreateProvider(handler);
        var (total, jobs) = await provider.SearchAsync(new("developer", "Philippines", 1, 10), default);
        Assert.Equal(2, total);
        Assert.Equal("9223372036854775807", jobs[0].Id);
        Assert.Equal("-9223372036854775808", jobs[1].Id);
        Assert.Equal("Hello & welcome", jobs[0].Snippet);
        Assert.Null(jobs[1].Company);
        Assert.Null(jobs[1].UpdatedText);
        Assert.Equal("OJT", jobs[1].EmploymentTypeText);
        Assert.Equal(1, handler.CallCount);
        Assert.Contains("\"ResultOnPage\":10", sentBody);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, ExternalProviderFailure.Configuration)]
    [InlineData(HttpStatusCode.TooManyRequests, ExternalProviderFailure.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, ExternalProviderFailure.Unavailable)]
    public async Task ProviderMapsFailures(HttpStatusCode status, ExternalProviderFailure expected)
    {
        var provider = CreateProvider(new StubHandler(_ => new HttpResponseMessage(status)));
        var error = await Assert.ThrowsAsync<ExternalProviderException>(() =>
            provider.SearchAsync(new("accounting", "Philippines", 1, 10), default));
        Assert.Equal(expected, error.Failure);
    }

    [Fact]
    public async Task ProviderRejectsMalformedPayloadAndMissingKeyWithoutCallingNetwork()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("{\"jobs\":[]}") });
        var badPayload = await Assert.ThrowsAsync<ExternalProviderException>(() =>
            CreateProvider(handler).SearchAsync(new("jobs", "Philippines", 1, 10), default));
        Assert.Equal(ExternalProviderFailure.InvalidResponse, badPayload.Failure);
        var missingKey = new JoobleJobProvider(new StubFactory(new HttpClient(handler)),
            new ConfigurationBuilder().Build(), new JoobleRequestBudget(TimeProvider.System));
        var noKey = await Assert.ThrowsAsync<ExternalProviderException>(() =>
            missingKey.SearchAsync(new("jobs", "Philippines", 1, 10), default));
        Assert.Equal(ExternalProviderFailure.Configuration, noKey.Failure);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Provider429ExhaustsLocalBudget()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var provider = CreateProvider(handler);
        for (var i = 0; i < 2; i++)
            await Assert.ThrowsAsync<ExternalProviderException>(() =>
                provider.SearchAsync(new("jobs", "Philippines", 1, 10), default));
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task NetworkFailureDoesNotExposeSecretBearingUrl()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException(
            "Connection failed at https://ph.jooble.org/api/isolated-test-key"));
        var provider = CreateProvider(handler);
        var error = await Assert.ThrowsAsync<ExternalProviderException>(() =>
            provider.SearchAsync(new("jobs", "Philippines", 1, 10), default));
        Assert.Equal(ExternalProviderFailure.Unavailable, error.Failure);
        Assert.DoesNotContain("isolated-test-key", error.ToString());
    }

    [Fact]
    public async Task LivePhilippineProviderSmokeOnlyWhenExplicitlyEnabled()
    {
        if (Environment.GetEnvironmentVariable("RUN_JOOBLE_LIVE_TEST") != "1") return;
        var config = new ConfigurationBuilder().AddUserSecrets("JobHunting-local-development").Build();
        Assert.False(string.IsNullOrWhiteSpace(config["JobProviders:Jooble:ApiKey"]));
        var provider = new JoobleJobProvider(new StubFactory(new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        }), config, new JoobleRequestBudget(TimeProvider.System));
        var internshipPages = new List<IReadOnlyList<ExternalJobResult>>();
        foreach (var query in new[]
        {
            new ExternalProviderQuery("software developer internship", "Philippines", 1, 5),
            new ExternalProviderQuery("software developer internship", "Philippines", 2, 5),
            new ExternalProviderQuery("accounting", "Philippines", 1, 5),
            new ExternalProviderQuery("jobs", "Philippines", 1, 5)
        })
        {
            var (total, jobs) = await provider.SearchAsync(query, default);
            Assert.True(total >= 0);
            Assert.All(jobs, job => Assert.True(long.TryParse(job.Id, out _)));
            if (query.Keywords.Contains("internship")) internshipPages.Add(jobs);
            Console.WriteLine($"Live Jooble search: keywords={query.Keywords}, page={query.Page}, total={total}, returned={jobs.Count}");
        }
        var overlap = internshipPages[0].Select(x => x.Id).Intersect(internshipPages[1].Select(x => x.Id)).Count();
        var internshipTitles = internshipPages.SelectMany(x => x).Count(x =>
            x.Title.Contains("intern", StringComparison.OrdinalIgnoreCase) ||
            x.Title.Contains("ojt", StringComparison.OrdinalIgnoreCase));
        var internshipTypes = internshipPages.SelectMany(x => x).Count(x =>
            x.EmploymentTypeText?.Contains("intern", StringComparison.OrdinalIgnoreCase) == true);
        var internshipSnippets = internshipPages.SelectMany(x => x).Count(x =>
            x.Snippet?.Contains("intern", StringComparison.OrdinalIgnoreCase) == true ||
            x.Snippet?.Contains("ojt", StringComparison.OrdinalIgnoreCase) == true);
        Console.WriteLine($"Live Jooble internship pages: overlappingIds={overlap}, internOrOjtTitles={internshipTitles}/10, internshipTypes={internshipTypes}/10, internOrOjtSnippets={internshipSnippets}/10");
    }

    private static JoobleJobProvider CreateProvider(StubHandler handler)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["JobProviders:Jooble:ApiKey"] = "isolated-test-key" }).Build();
        return new JoobleJobProvider(new StubFactory(new HttpClient(handler)), config,
            new JoobleRequestBudget(TimeProvider.System));
    }

    private sealed class StubProvider : IExternalJobProvider
    {
        public ExternalProviderQuery? LastQuery { get; private set; }
        public int CallCount { get; private set; }
        public IReadOnlyList<ExternalJobResult> Jobs { get; init; } = [];
        public Task<(long TotalCount, IReadOnlyList<ExternalJobResult> Jobs)> SearchAsync(
            ExternalProviderQuery query, CancellationToken ct)
        {
            CallCount++;
            LastQuery = query;
            return Task.FromResult((50L, Jobs));
        }
    }

    private sealed class StubFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        public int CallCount { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(response(request));
        }
    }
}
