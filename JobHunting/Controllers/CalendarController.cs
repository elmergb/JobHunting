using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobHunting.Controllers;

[ApiController]
[Authorize]
[Route("api/calendar/events")]
public sealed class CalendarController(CalendarService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime start, [FromQuery] DateTime end,
        [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, [FromQuery] string? type, CancellationToken ct) =>
        (await service.ListAsync(start, end, startDate, endDate, type, ct)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CalendarEventRequest request, CancellationToken ct) =>
        (await service.CreateAsync(request, ct)).ToActionResult(this);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        (await service.GetAsync(id, ct)).ToActionResult(this);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CalendarEventRequest request, CancellationToken ct) =>
        (await service.UpdateAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        (await service.DeleteAsync(id, ct)).ToActionResult(this);
}
