using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Application.Settings;
using JobHunting.Domain.Entities;
using JobHunting.Infrastructure;
using JobHunting.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Security.Claims;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ── Services ────────────────────────────────────────────────────────────────

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Infrastructure (DbContext + repositories)
builder.Services.AddInfrastructure(builder.Configuration);

// Jwt settings — bind from config so IOptions<JwtSettings> is injectable
builder.Services.AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .Validate(x => x.AccessTokenExpiryMinutes > 0 && x.RefreshTokenExpiryDays > 0 && x.SessionLifetimeDays > 0 &&
        x.Secret.Length >= 32 && !string.IsNullOrWhiteSpace(x.Issuer) && !string.IsNullOrWhiteSpace(x.Audience),
        "JWT configuration requires a signing key of at least 32 characters, issuer, audience, and positive lifetimes")
    .ValidateOnStart();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth-login", context => AuthLimit(context, 5, TimeSpan.FromMinutes(1)));
    options.AddPolicy("auth-register", context => AuthLimit(context, 5, TimeSpan.FromMinutes(10)));
    options.AddPolicy("auth-refresh", context => AuthLimit(context, 30, TimeSpan.FromMinutes(1)));
    options.AddPolicy("auth-password", context => AuthLimit(context, 5, TimeSpan.FromMinutes(15),
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirst("sub")?.Value));
    options.AddPolicy("external-search", context => AuthLimit(context, 5, TimeSpan.FromMinutes(1),
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirst("sub")?.Value));
});

static RateLimitPartition<string> AuthLimit(HttpContext context, int permits, TimeSpan window, string? userId = null) =>
    RateLimitPartition.GetFixedWindowLimiter(userId ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0, AutoReplenishment = true });

// Application services
builder.Services.AddScoped<IJobApplicationService, JobApplicationService>();
builder.Services.AddScoped<IJobPostingService, JobPostingService>();
builder.Services.AddScoped<ExternalJobSearchService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddScoped<ScheduleConflictService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICareerPreferenceService, CareerPreferenceService>();
builder.Services.AddSingleton<ICareerSuggestionService, CareerSuggestionService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IResumeService, ResumeService>();

builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
// Password hasher
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services.AddHttpContextAccessor();

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()!;

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var rawSessionId = context.Principal?.FindFirst("sid")?.Value;
            if (!Guid.TryParse(rawSessionId, out var sessionId) ||
                !await context.HttpContext.RequestServices.GetRequiredService<IRefreshSessionStore>()
                    .IsActiveAsync(sessionId, DateTime.UtcNow, context.HttpContext.RequestAborted))
                context.Fail("Session is no longer active");
        }
    };
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer           = true,
        ValidateAudience         = true,
        ValidateLifetime         = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer              = jwtSettings.Issuer,
        ValidAudience            = jwtSettings.Audience,
        IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
        ClockSkew                = TimeSpan.Zero   
    };
});



var MyAllowSpecificOrigins = "_myAllowSpecificOrigins";


builder.Services.AddCors(options =>
{
    options.AddPolicy(name: MyAllowSpecificOrigins,
                      policy =>
                      {
                          policy.WithOrigins(builder.Configuration.GetSection("Auth:AllowedOrigins").Get<string[]>() ?? [])
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials();
                      });
});


builder.Services.AddAuthorization();


var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors(MyAllowSpecificOrigins);
app.UseAuthentication();   
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

app.Run();
