using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JobHunting.Controllers
{
    [ApiController]
    [Route("api/auth")]
    [Produces("application/json")]
    public class AuthController : ControllerBase
    {
        private const string RefreshCookie = "jobhunt_refresh";
        private readonly IAuthService _service;
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;
    
        public AuthController(IAuthService service, IConfiguration configuration, IWebHostEnvironment environment)
        {
            _service = service;
            _configuration = configuration;
            _environment = environment;
        
        }

        [HttpPost("login")]
        [EnableRateLimiting("auth-login")]
        public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct = default)
        {
            var result = await _service.LoginAsync(request, ct);
            if (result.IsFailure) return result.ToActionResult(this);
            SetRefreshCookie(result.Value!);
            return Ok(result.Value!.Access);
        }

        [HttpPost("refresh")]
        [EnableRateLimiting("auth-refresh")]
        public async Task<IActionResult> Refresh(CancellationToken ct = default)
        {
            if (!TrustedOrigin()) return Forbid();

            Request.Cookies.TryGetValue(RefreshCookie, out var token);

            var result = await _service.RefreshAsync(token, ct);

            if (result.IsFailure)
            {
                ClearRefreshCookie();
                return result.ToActionResult(this);
            }

            SetRefreshCookie(result.Value!);

            return Ok(result.Value!.Access);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout(CancellationToken ct = default)
        {
            if (!TrustedOrigin()) return Forbid();
            Request.Cookies.TryGetValue(RefreshCookie, out var token);
            await _service.LogoutAsync(token, ct);
            ClearRefreshCookie();
            return NoContent();
        }

        private bool TrustedOrigin()
        {
            if (!Request.Headers.TryGetValue("Origin", out var origin))
                return false;

            return _configuration.GetSection("Auth:AllowedOrigins").
                Get<string[]>()?.Contains(origin.ToString(), 
                StringComparer.OrdinalIgnoreCase) == true;
        }

        private void SetRefreshCookie(JobHunting.Application.Dtos.Responses.AuthTokens tokens) =>
            Response.Cookies.Append(RefreshCookie, tokens.RefreshToken,
                CookieOptions(tokens.RefreshExpiresAt));

        private void ClearRefreshCookie() => 
            Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTime.UtcNow));

        private CookieOptions CookieOptions(DateTime expiry) => new()
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/auth",
            Expires = new DateTimeOffset(expiry, TimeSpan.Zero)
        };

        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> GetMe(CancellationToken ct = default)
        {
            var result = await _service.GetCurrentUser(ct);
            return result.ToActionResult(this);
        }

    }
}
