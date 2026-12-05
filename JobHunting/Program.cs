using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Application.Settings;
using JobHunting.Domain.Entities;
using JobHunting.Infrastructure;
using JobHunting.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ── Services ────────────────────────────────────────────────────────────────

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Infrastructure (DbContext + repositories)
builder.Services.AddInfrastructure(builder.Configuration);

// Jwt settings — bind from config so IOptions<JwtSettings> is injectable
builder.Services.AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .Validate(x => x.AccessTokenExpiryMinutes > 0 && x.RefreshTokenExpiryDays > 0 && x.SessionLifetimeDays > 0,
        "JWT and session lifetimes must be positive")
    .ValidateOnStart();

// Application services
builder.Services.AddScoped<IJobApplicationService, JobApplicationService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddScoped<ScheduleConflictService>();
builder.Services.AddScoped<IUserService, UserService>();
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
app.UseAuthorization();

app.MapControllers();

app.Run();
