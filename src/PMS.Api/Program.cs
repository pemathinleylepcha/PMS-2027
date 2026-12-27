using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using PMS.Api.Authentication;
using PMS.Api.Errors;
using PMS.Api.Middleware;
using PMS.Api.OpenApi;
using PMS.Api.Seeding;
using PMS.Application;
using PMS.Infrastructure;
using PMS.Infrastructure.Persistence;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Logging — structured, correlation-id aware, configured from appsettings.
// ---------------------------------------------------------------------------
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

// ---------------------------------------------------------------------------
// Layers
// ---------------------------------------------------------------------------
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

// ---------------------------------------------------------------------------
// API surface
// ---------------------------------------------------------------------------
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
        // Enums travel as their names so a client never has to know the numeric order, and a contract
        // that gains a member does not silently change meaning.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHttpContextAccessor();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<PmsDocumentTransformer>();
    options.AddOperationTransformer<PmsOperationTransformer>();
});

// ---------------------------------------------------------------------------
// Errors — one problem-details contract for validation, auth and unhandled faults.
// ---------------------------------------------------------------------------
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------------------------------------------------------------------------
// Authentication / authorisation — bearer JWT, deny by default.
// ---------------------------------------------------------------------------
builder.Services.AddPmsJwtAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddPmsRateLimiting(builder.Configuration);

// ---------------------------------------------------------------------------
// Health checks — liveness never touches dependencies; readiness does.
// ---------------------------------------------------------------------------
builder.Services
    .AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddDbContextCheck<PmsDbContext>("database", tags: ["ready"]);

// ---------------------------------------------------------------------------
// Forwarded headers — NGINX terminates TLS and proxies to this API.
// ---------------------------------------------------------------------------
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
        | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto);

var app = builder.Build();

// ---------------------------------------------------------------------------
// Single-page app — the React build is served from the API origin so /dashboard,
// /admin and /sign-in resolve without a separate dev server. The root defaults to
// web/dist beside the solution and can be overridden with Spa:Root.
// ---------------------------------------------------------------------------
var spaRoot = builder.Configuration["Spa:Root"];

if (string.IsNullOrWhiteSpace(spaRoot))
{
    spaRoot = Path.GetFullPath(
        Path.Combine(builder.Environment.ContentRootPath, "..", "..", "web", "dist"));
}

var spaIndex = Path.Combine(spaRoot, "index.html");
var spaAvailable = File.Exists(spaIndex);

app.UseForwardedHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();

// Static assets are served before routing and authorisation, so the console page itself is public
// HTML. Every call it makes goes to /api/sys, which requires the Administrator role.
app.UseStaticFiles();

if (spaAvailable)
{
    var spaFiles = new PhysicalFileProvider(spaRoot);

    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = spaFiles });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = spaFiles });
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseSerilogRequestLogging();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options
        .WithTitle("PMS-2027 API")
        .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient)).AllowAnonymous();

    // Landing page for local development: without a SPA build the API has no UI of its own, so send
    // the browser straight to the Scalar reference instead of a bare 404.
    if (!spaAvailable)
    {
        app.MapGet("/", () => Results.Redirect("/scalar/v1"))
            .AllowAnonymous()
            .ExcludeFromDescription();
    }

    await StartupDataSeeder
        .SeedAsync(app.Services, app.Configuration, app.Environment, app.Logger)
        .ConfigureAwait(false);
}

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("live")
}).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
}).AllowAnonymous();

// Single browser entry point for the system console.
app.MapGet("/sys", () => Results.Redirect("/sys/index.html"))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.MapControllers();

// Client-side routes fall through to the SPA shell so a deep link or a refresh on /dashboard or
// /admin loads the app instead of a 401 from the deny-by-default fallback policy. API, health,
// Scalar, the system console and the server-rendered forms keep their own 404.
if (spaAvailable)
{
    app.MapFallback(async context =>
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (path.StartsWith("/api", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/scalar", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/openapi", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/sys", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/forms", StringComparison.OrdinalIgnoreCase))
        {
            // Deny by default still holds outside the SPA: an unmatched API route challenges an
            // anonymous caller and only reveals a 404 once the caller is authenticated.
            var status = context.User.Identity?.IsAuthenticated == true
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status401Unauthorized;

            await Results.Problem(statusCode: status).ExecuteAsync(context).ConfigureAwait(false);

            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";

        await context.Response.SendFileAsync(spaIndex).ConfigureAwait(false);
    }).AllowAnonymous().ExcludeFromDescription();
}

await app.RunAsync().ConfigureAwait(false);
