using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using Microsoft.Extensions.Configuration;

namespace JobHunting.Infrastructure.ExternalJobs;

public sealed class JoobleJobProvider(IHttpClientFactory clients, IConfiguration config, JoobleRequestBudget budget)
    : IExternalJobProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);

    public async Task<(long TotalCount, IReadOnlyList<ExternalJobResult> Jobs)> SearchAsync(
        ExternalProviderQuery query, CancellationToken ct)
    {
        var key = config["JobProviders:Jooble:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            throw new ExternalProviderException(ExternalProviderFailure.Configuration);
        if (!budget.TryReserve())
            throw new ExternalProviderException(ExternalProviderFailure.RateLimited);

        // The key is in the URL path. Never include the request URI in exceptions or logs.
        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://ph.jooble.org/api/" + Uri.EscapeDataString(key));
        request.Content = JsonContent.Create(new JoobleSearchRequest(query.Keywords, query.Location,
            query.Page, query.PageSize), options: JsonOptions);
        try
        {
            using var response = await clients.CreateClient("Jooble").SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, ct);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                budget.ExhaustToday();
                throw new ExternalProviderException(ExternalProviderFailure.RateLimited);
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new ExternalProviderException(ExternalProviderFailure.Configuration);
            if (!response.IsSuccessStatusCode)
                throw new ExternalProviderException(ExternalProviderFailure.Unavailable);

            await response.Content.LoadIntoBufferAsync(1_000_000, ct);

            await using var stream = await response.Content.ReadAsStreamAsync(ct);

            using var document = await JsonDocument.ParseAsync(stream, new JsonDocumentOptions { MaxDepth = 16 }, ct);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("totalCount", out var totalElement) || !totalElement.TryGetInt64(out var total) || total < 0 ||
                !root.TryGetProperty("jobs", out var jobsElement) || jobsElement.ValueKind != JsonValueKind.Array)
                throw new ExternalProviderException(ExternalProviderFailure.InvalidResponse);

            var jobs = new List<ExternalJobResult>();
            foreach (var job in jobsElement.EnumerateArray())
            {
                if (job.ValueKind != JsonValueKind.Object || !job.TryGetProperty("id", out var id) ||
                    id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out var numericId)) continue;
                var title = Text(job, "title");
                var link = Text(job, "link");
                if (string.IsNullOrWhiteSpace(title) || !Uri.TryCreate(link, UriKind.Absolute, out var uri) ||
                    uri.Scheme != Uri.UriSchemeHttps) continue;
                jobs.Add(new ExternalJobResult(numericId.ToString(CultureInfo.InvariantCulture), "jooble-ph",
                    title, Text(job, "company"), Text(job, "location"), PlainText(Text(job, "snippet")),
                    Text(job, "salary"), Text(job, "source"), Text(job, "type"), uri.AbsoluteUri,
                    Text(job, "updated")));
            }
            return (total, jobs);
        }
        catch (ExternalProviderException) { throw; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ExternalProviderException(ExternalProviderFailure.Unavailable);
        }
        catch (HttpRequestException)
        {
            throw new ExternalProviderException(ExternalProviderFailure.Unavailable);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException or RegexMatchTimeoutException)
        {
            throw new ExternalProviderException(ExternalProviderFailure.InvalidResponse);
        }
    }

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() : null;

    private static string? PlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;

        var decoded = WebUtility.HtmlDecode(html.Length > 8000 ? html[..8000] : html);
        decoded = Regex.Replace(decoded, @"<(script|style)\b[^>]*>[\s\S]*?</\1\s*>", " ",
            RegexOptions.IgnoreCase, RegexTimeout);
        decoded = Regex.Replace(decoded, @"<[^>]*>", " ", RegexOptions.None, RegexTimeout);
        decoded = Regex.Replace(decoded, @"\s+", " ", RegexOptions.None, RegexTimeout).Trim();
        return decoded.Length > 4000 ? decoded[..4000] : decoded;
    }

    private sealed record JoobleSearchRequest(string Keywords, string Location, int Page,
        [property: JsonPropertyName("ResultOnPage")] int ResultOnPage);
}
