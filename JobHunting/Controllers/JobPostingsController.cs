using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Service;
using Microsoft.AspNetCore.Mvc;

namespace JobHunting.Controllers;

[ApiController]
[Route("api/job-postings")]
public sealed class JobPostingsController(JobPostingService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] JobPostingQuery query, CancellationToken ct) =>
        (await service.SearchAsync(query, ct)).ToActionResult(this);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        (await service.GetAsync(id, ct)).ToActionResult(this);
}
