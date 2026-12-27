using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wardrobe.Api.Configuration;
using Wardrobe.Api.Errors;
using Wardrobe.Application.Providers;
using Wardrobe.Infrastructure.Providers;

var builder = WebApplication.CreateBuilder(args);
var options = WardrobeOptions.Read(builder.Configuration, builder.Environment);

if (builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
    throw new InvalidOperationException("Use loopback URL configuration only; custom Kestrel endpoints are unavailable in WP-00.");

// Refuse wildcard/public URL configuration, even when supplied through ASPNETCORE_URLS.
var urls = builder.Configuration["urls"] ?? "http://127.0.0.1:5080";
foreach (var address in urls.Split(';', StringSplitOptions.RemoveEmptyEntries))
{
    if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || !uri.IsLoopback ||
        (uri.Scheme != "http" && uri.Scheme != "https"))
        throw new InvalidOperationException("WP-00 supports loopback HTTP/HTTPS URLs only.");
}
// Explicit endpoints prevent Kestrel configuration from bypassing the loopback URL check.
builder.WebHost.ConfigureKestrel(server =>
{
    // Keep a later appsettings reload from adding endpoints after the startup check.
    server.Configure(builder.Configuration.GetSection("Kestrel"), reloadOnChange: false);
    server.Limits.MaxRequestBodySize = options.MaxUploadMiB * 1024L * 1024L + 64 * 1024;
    foreach (var address in urls.Split(';', StringSplitOptions.RemoveEmptyEntries))
    {
        var uri = new Uri(address);
        server.ListenLocalhost(uri.Port, listener =>
        {
            if (uri.Scheme == "https") listener.UseHttps();
        });
    }
});

builder.Services.AddSingleton(options);
builder.Services.AddSingleton<IProviderModeCatalog>(new LocalProviderModeCatalog(options.Providers));
builder.Services.AddControllers().AddJsonOptions(json =>
{
    json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    json.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.Configure<ApiBehaviorOptions>(behavior =>
{
    behavior.InvalidModelStateResponseFactory = context =>
    {
        // Do not echo attempted values, exception text, or input into error responses.
        var errors = context.ModelState.Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(entry => entry.Key, _ => new[] { "The supplied value is invalid." });
        var problem = new ValidationProblemDetails(errors) { Status = 400, Title = "Request validation failed" };
        ApiProblems.Enrich(context.HttpContext, problem);
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    };
});
builder.Services.AddProblemDetails(problem =>
    problem.CustomizeProblemDetails = context => ApiProblems.Enrich(context.HttpContext, context.ProblemDetails));
builder.Services.AddExceptionHandler<SafeExceptionHandler>();
builder.Services.AddOpenApi("v1");
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(cookie =>
{
    cookie.Cookie.Name = "__Host-Wardrobe.Session";
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    cookie.Cookie.SameSite = SameSiteMode.Strict;
    cookie.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    cookie.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    cookie.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(authorization =>
    authorization.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddAntiforgery(antiforgery =>
{
    antiforgery.HeaderName = "X-XSRF-TOKEN";
    antiforgery.Cookie.Name = "__Host-Wardrobe.Antiforgery";
    antiforgery.Cookie.HttpOnly = true;
    antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    antiforgery.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.Configure<MvcOptions>(mvc => mvc.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
if (app.Environment.IsDevelopment())
    app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();

app.Logger.LogInformation("Provider modes: AI={Ai}; background={Background}; weather={Weather}. No external adapters are installed.",
    options.Providers.Ai, options.Providers.Background, options.Providers.Weather);
app.Run();

// Reserved for the future WebApplicationFactory integration harness.
public partial class Program { }
