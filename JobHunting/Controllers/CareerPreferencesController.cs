using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobHunting.Controllers;

[ApiController]
[Authorize]
[Route("api/users/me")]
public sealed class CareerPreferencesController(ICareerPreferenceService service) : ControllerBase
{
    [HttpGet("career-preferences")]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        (await service.GetAsync(ct)).ToActionResult(this);

    [HttpPut("career-preferences")]
    public async Task<IActionResult> Update([FromBody] SaveCareerPreferencesRequest request, CancellationToken ct) =>
        (await service.UpdateAsync(request, ct)).ToActionResult(this);

    [HttpPost("onboarding/complete")]
    public async Task<IActionResult> Complete([FromBody] SaveCareerPreferencesRequest request, CancellationToken ct) =>
        (await service.CompleteAsync(request, ct)).ToActionResult(this);

    [HttpPost("onboarding/skip")]
    public async Task<IActionResult> Skip(CancellationToken ct) =>
        (await service.SkipAsync(ct)).ToActionResult(this);
}
