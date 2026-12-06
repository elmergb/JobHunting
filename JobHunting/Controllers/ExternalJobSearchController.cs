using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JobHunting.Controllers;

[ApiController]
[Authorize]
[Route("api/job-postings/external")]
public sealed class ExternalJobSearchController(ExternalJobSearchService service) : ControllerBase
{
    [HttpPost("search")]
    [EnableRateLimiting("external-search")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Search([FromBody] ExternalJobSearchRequest request, CancellationToken ct)
    {
        var result = await service.SearchAsync(request, ct);
        if (result.Error?.Code == "provider_rate_limited")
            return StatusCode(StatusCodes.Status429TooManyRequests, result.Error);
        if (result.Error?.Code == "provider_unavailable")
            return StatusCode(StatusCodes.Status502BadGateway, result.Error);
        if (result.Error?.Code == "provider_configuration")
            return StatusCode(StatusCodes.Status503ServiceUnavailable, result.Error);
        return result.ToActionResult(this);
    }
}
