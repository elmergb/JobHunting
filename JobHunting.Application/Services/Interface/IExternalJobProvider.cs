using JobHunting.Application.Dtos.Responses;

namespace JobHunting.Application.Services.Interface;

public sealed record ExternalProviderQuery(string Keywords, string Location, int Page, int PageSize);

public interface IExternalJobProvider
{
    Task<(long TotalCount, IReadOnlyList<ExternalJobResult> Jobs)> SearchAsync(
        ExternalProviderQuery query, CancellationToken ct);
}

public enum ExternalProviderFailure { Configuration, RateLimited, Unavailable, InvalidResponse }

public sealed class ExternalProviderException(ExternalProviderFailure failure) : Exception
{
    public ExternalProviderFailure Failure { get; } = failure;
}
