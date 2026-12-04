using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain.Primatives;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace JobHunting.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/job/application")]
    [Produces("application/json")]
    public class JobApplicationController : ControllerBase
    {
        private readonly IJobApplicationService _service;
        public JobApplicationController(IJobApplicationService service)
        {
            _service = service;
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateJobApplicationRequest request, CancellationToken ct = default)
        {
            var result = await _service.CreateAsync(request, ct);

            return result.ToActionResult(this);
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get([FromRoute]Guid id, CancellationToken ct = default)
        {
            var result = await _service.GetByIdAsync(id, ct);

            return result.ToActionResult(this);
        }

        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken ct = default)
        {
            var result = await _service.GetUserPipelineAsync(ct);

            return result.ToActionResult(this);
        }

        /// <summary>Partially updates the authenticated user's application details without changing its company or status.</summary>
        [HttpPatch("{id:guid}")]
        [ProducesResponseType(typeof(JobHunting.Application.Dtos.Responses.ApplicationResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateJobApplicationRequest request, CancellationToken ct = default) =>
            (await _service.UpdateAsync(id, request, ct)).ToActionResult(this);

        /// <summary>Changes an owned application's status to any other supported status.</summary>
        [HttpPatch("{id:guid}/status")]
        [ProducesResponseType(typeof(JobHunting.Application.Dtos.Responses.ApplicationResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateStatus([FromRoute] Guid id, [FromBody] MoveStatusRequest request, CancellationToken ct = default) =>
            (await _service.MoveStatusAsync(id, request, ct)).ToActionResult(this);

        /// <summary>Deletes an owned application and its existing dependent history, interviews, and offer. Shared companies are retained.</summary>
        [HttpDelete("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Delete([FromRoute] Guid id, CancellationToken ct = default) =>
            (await _service.DeleteAsync(id, ct)).ToActionResult(this);
    }
}
