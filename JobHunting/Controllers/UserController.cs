using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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
        [EnableRateLimiting("auth-register")]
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

        [HttpPut("change/password")]
        [Authorize]
        [EnableRateLimiting("auth-password")]
        public async Task<IActionResult> ChangePassword([FromBody]ChangeProfile.ChangePassword password, CancellationToken ct = default)
        {
            var result = await _service.ChangePasswordAsync(password, ct);

            return result.ToActionResult(this);
        }
    }
}
