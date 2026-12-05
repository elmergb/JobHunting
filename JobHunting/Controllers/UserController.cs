using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobHunting.Controllers
{
    [ApiController]
    [Route("api/users")]
    [Produces("application/json")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _service;
        private readonly ICurrentUserService _currentUser;

        public UserController(IUserService service, ICurrentUserService currentUser)
        {
            _service = service;
            _currentUser = currentUser;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody]CreateUserRequest request, CancellationToken ct = default)
        {
            var result = await _service.CreateAsync(request, ct);
            return result.ToActionResult(this);
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        public async Task<IActionResult> GetById([FromRoute] Guid id, CancellationToken ct = default)
        {
            if (!Guid.TryParse(_currentUser.UserId, out var currentUserId) || currentUserId != id)
                return Forbid();
            var result = await _service.GetByIdAsync(id, ct);
            return result.ToActionResult(this);
        }
    }
}
