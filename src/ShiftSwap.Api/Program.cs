using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using ShiftSwap.Api.Auth;
using ShiftSwap.Api.Errors;
using ShiftSwap.Api.Features.Audit;
using ShiftSwap.Api.Features.Auth;
using ShiftSwap.Api.Features.Leave;
using ShiftSwap.Api.Features.Shifts;
using ShiftSwap.Api.Features.Swaps;
using ShiftSwap.Api.Features.Team;
using ShiftSwap.Api.Setup;
using ShiftSwap.Infrastructure;
using ShiftSwap.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

// Data
services.AddDbContext<AppDbContext>((sp, options) => options.UseNpgsql(ConnectionStrings.Resolve(sp.GetRequiredService<IConfiguration>())));
services.AddDataProtection().SetApplicationName("ShiftSwap").PersistKeysToDbContext<AppDbContext>();
services.AddSingleton(TimeProvider.System);
services.AddScoped<RowLocks>().AddScoped<ScheduleReader>().AddScoped<AuditLog>().AddScoped<DemoSeeder>();
services.AddOptions<DemoOptions>().BindConfiguration("Demo");
services.AddHostedService<DemoResetService>();

// Features
services.AddSchedulingRules();
services.AddScoped<ShiftService>().AddScoped<LeaveService>().AddScoped<SwapService>();

// Login: ASP.NET Core Identity with a cookie. SameSite=Strict keeps other sites from using it (CSRF).
services.AddHttpContextAccessor();
services.AddScoped<CurrentEmployee>();
services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
services.AddIdentityCore<AppUser>(o => o.User.RequireUniqueEmail = true).AddEntityFrameworkStores<AppDbContext>().AddSignInManager();
services.ConfigureApplicationCookie(cookie =>
{
    cookie.Cookie.Name = "shiftswap";
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.SameSite = SameSiteMode.Strict;
    cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // plain http is only used on localhost
    cookie.ExpireTimeSpan = TimeSpan.FromDays(7);
    cookie.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    cookie.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
services.AddScoped<IAuthorizationHandler, ManagerRequirementHandler>();
services.AddAuthorizationBuilder()
    .AddPolicy(ManagerRequirement.Policy, policy => policy.RequireAuthenticatedUser().AddRequirements(new ManagerRequirement()));

services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = 429;
    limiter.AddPolicy(AuthEndpoints.LoginRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimiting:LoginsPerMinute", 30),
            Window = TimeSpan.FromMinutes(1),
        }));
});

// HTTP
services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)));
services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
services.AddProblemDetails();
services.AddExceptionHandler<ApiExceptionHandler>();
services.AddValidation();
services.AddOpenApi(o => o.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "ShiftSwap API";
    document.Info.Description = "Leave requests and shift swaps. Sign in with POST /api/auth/login; the cookie does the rest.";
    return Task.CompletedTask;
}));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    var demo = scope.ServiceProvider.GetRequiredService<IOptions<DemoOptions>>().Value;
    if (demo.Enabled)
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedIfNeededAsync(demo.MaxAge);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use((http, next) =>
{
    http.Response.Headers.XContentTypeOptions = "nosniff";
    http.Response.Headers["Referrer-Policy"] = "same-origin";
    if (!http.Request.Path.StartsWithSegments("/docs")) // the API reference page needs inline scripts
        http.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    return next(http);
});

// The built Vue app. Files in /assets have a content hash in their name, so they can be cached for good.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = file => file.Context.Response.Headers.CacheControl =
        file.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference("/docs", o => o.WithTitle("ShiftSwap API"));
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok("ok") : Results.StatusCode(503)).ExcludeFromDescription();

var api = app.MapGroup("/api").RequireAuthorization().ProducesProblem(401);
api.MapAuth();
api.MapTeam();
api.MapShifts();
api.MapLeave();
api.MapSwaps();
api.MapAudit();

app.MapFallback("/api/{**path}", () => Results.Problem(statusCode: 404)).ExcludeFromDescription();
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache",
});

app.Run();

public partial class Program;
