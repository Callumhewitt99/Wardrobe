using System.Net;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Api.Commands;
using Wardrobe.Api.Configuration;
using Wardrobe.Api.Errors;
using Wardrobe.Api.Jobs;
using Wardrobe.Api.Security;
using Wardrobe.Application.Images;
using Wardrobe.Application.Providers;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Application.Weather;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Jobs;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Providers;
using Wardrobe.Infrastructure.Recognition;
using Wardrobe.Infrastructure.Security;
using Wardrobe.Infrastructure.Storage;
using Wardrobe.Infrastructure.Styling;
using Wardrobe.Infrastructure.Trips;
using Wardrobe.Infrastructure.Wardrobe;
using Wardrobe.Infrastructure.Weather;

var ownerCommand = args.Length > 0 && args[0] == "owner";
var dataCommand = args.Length > 0 && args[0] == "data";
if (ownerCommand && (args.Length != 2 || args[1] is not ("setup" or "reset-password")))
{
    Console.Error.WriteLine("Usage: Wardrobe.Api owner setup | owner reset-password. Configure DATA_ROOT through the environment.");
    Environment.ExitCode = 2;
    return;
}
if (dataCommand && !DataCommand.IsValid(args))
{
    Console.Error.WriteLine("Usage: Wardrobe.Api data backup <new-directory> | data restore <backup-directory> <new-data-directory>.");
    Environment.ExitCode = 2;
    return;
}

var builder = WebApplication.CreateBuilder(ownerCommand || dataCommand ? [] : args);
var options = WardrobeOptions.Read(builder.Configuration, builder.Environment);
var listeners = LoopbackBinding.Read(builder.Configuration);
var storage = new PrivateDataDirectory(options.DataRoot);
var documentGeneration = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
var mediaOptions = new WardrobeMediaOptions(options.MaxUploadMiB * 1024L * 1024L,
    options.MaxImageMegapixels * 1_000_000L, options.JobMaxAttempts);

builder.WebHost.PreferHostingUrls(false);
builder.WebHost.ConfigureKestrel(server =>
{
    server.Configure(builder.Configuration.GetSection("Kestrel"), reloadOnChange: false);
    server.Limits.MaxRequestBodySize = options.MaxUploadMiB * 1024L * 1024L + 64 * 1024;
    foreach (var address in listeners)
        server.ListenLocalhost(address.Port, listener =>
        {
            if (address.Scheme == Uri.UriSchemeHttps) listener.UseHttps();
        });
});

builder.Services.AddSingleton(options);
builder.Services.AddSingleton(options.Authentication);
builder.Services.AddSingleton(storage);
builder.Services.AddSingleton(mediaOptions);
builder.Services.AddSingleton(options.Vision);
builder.Services.AddSingleton(options.Stylist);
builder.Services.AddSingleton(options.StylistLimits);
builder.Services.AddSingleton<DisabledClothingVisionProvider>();
builder.Services.AddSingleton<FakeClothingVisionProvider>();
builder.Services.AddHttpClient<OpenAiClothingVisionProvider>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(CreateProviderHandler).RedactLoggedHeaders(_ => true);
builder.Services.AddHttpClient<OpenAiStylistProvider>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(CreateProviderHandler).RedactLoggedHeaders(_ => true);
builder.Services.AddSingleton<DisabledStylistProvider>();
builder.Services.AddSingleton<FakeStylistProvider>();
builder.Services.AddScoped<IStylistProvider>(services => options.Providers.Ai switch
{
    AiMode.Fake => services.GetRequiredService<FakeStylistProvider>(),
    AiMode.Real => services.GetRequiredService<OpenAiStylistProvider>(),
    _ => services.GetRequiredService<DisabledStylistProvider>()
});
builder.Services.AddScoped<IStylist, Stylist>();
builder.Services.AddScoped<IOutfitCatalog, OutfitCatalog>();
builder.Services.AddScoped<IWearHistory, WearHistory>();
builder.Services.AddSingleton(new TripPlanningOptions(options.AllowCloudTripPlanning));
builder.Services.AddScoped<ITripCatalog, TripCatalog>();
builder.Services.AddScoped<ITripGeneration, TripGeneration>();
builder.Services.AddScoped<IClothingVisionProvider>(services => options.Providers.Ai switch
{
    AiMode.Fake => services.GetRequiredService<FakeClothingVisionProvider>(),
    AiMode.Real => services.GetRequiredService<OpenAiClothingVisionProvider>(),
    _ => services.GetRequiredService<DisabledClothingVisionProvider>()
});
builder.Services.AddScoped<IClothingRecognition, ClothingRecognition>();
builder.Services.AddScoped<ClothingTaggingExecutor>();
builder.Services.AddSingleton<PrivateAssetStore>();
builder.Services.AddSingleton(options.BackgroundRemoval);
builder.Services.AddSingleton<LocalMaskProcess>();
builder.Services.AddSingleton<IImageProcessor, LocalImageProcessor>();
builder.Services.AddSingleton<IBackgroundRemovalProcessor, BackgroundRemoval>();
builder.Services.AddScoped<IClothingCatalog, ClothingCatalog>();
builder.Services.AddScoped<IWardrobeStatistics, WardrobeStatistics>();
builder.Services.AddSingleton(options.Weather);
builder.Services.AddSingleton<WeatherCache>();
builder.Services.AddHttpClient<OpenMeteo>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(8);
        client.MaxResponseContentBufferSize = 64 * 1024;
    })
    .ConfigurePrimaryHttpMessageHandler(CreateProviderHandler)
    .RemoveAllLoggers();
builder.Services.AddScoped<IWeatherContext, WeatherContextService>();
builder.Services.AddScoped<IClothingUpload, ClothingUpload>();
builder.Services.AddScoped<ClothingJobRunner>();
if (!ownerCommand && !dataCommand && !documentGeneration) builder.Services.AddHostedService<ClothingProcessingWorker>();
builder.Services.Configure<FormOptions>(form =>
{
    // Accepted raw files stay in a bounded RAM buffer, never ASPNETCORE_TEMP.
    // The global body limit also applies to chunked requests and all combined parts.
    var bodyLimit = mediaOptions.MaxUploadBytes + 64 * 1024;
    form.BufferBody = false;
    form.MemoryBufferThreshold = checked((int)bodyLimit);
    form.MultipartBodyLengthLimit = bodyLimit;
    form.MultipartBoundaryLengthLimit = 128;
    form.MultipartHeadersLengthLimit = 4096;
    form.ValueCountLimit = 8;
    form.ValueLengthLimit = 2048;
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IProviderModeCatalog>(new LocalProviderModeCatalog(options.Providers));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentOwner, CurrentOwner>();
builder.Services.AddDbContext<WardrobeDbContext>(database =>
    database.UseSqlite(storage.ConnectionString()).EnableSensitiveDataLogging(false));
builder.Services.AddSingleton<IPasswordHasher<Owner>, PasswordHasher<Owner>>();
builder.Services.AddSingleton<OwnerPasswordVerifier>();
builder.Services.AddScoped<IOwnerAuthentication, OwnerAuthentication>();
builder.Services.AddScoped<IOwnerPreferences, OwnerPreferenceService>();
builder.Services.AddScoped<OwnerAdministration>();
builder.Services.AddScoped<DataBackup>();
builder.Services.AddScoped<OwnerCookieEvents>();
builder.Services.AddScoped<CsrfTokens>();
builder.Services.AddScoped<ApiAntiforgeryFilter>();
builder.Services.AddScoped<RequireHttpsForAuthFilter>();
builder.Services.AddSingleton<IAntiforgeryAdditionalDataProvider, SessionAntiforgeryData>();

var protection = builder.Services.AddDataProtection().SetApplicationName("Threadkeep.OwnerAuth.v1")
    .PersistKeysToFileSystem(new DirectoryInfo(storage.KeysPath));
if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi(protectToLocalMachine: false);

builder.Services.AddControllers().AddJsonOptions(json =>
{
    json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    json.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.Configure<ApiBehaviorOptions>(behavior =>
{
    behavior.InvalidModelStateResponseFactory = context =>
    {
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
    cookie.Cookie.Path = "/";
    cookie.Cookie.HttpOnly = true;
    cookie.Cookie.IsEssential = true;
    cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    cookie.Cookie.SameSite = SameSiteMode.Strict;
    cookie.ExpireTimeSpan = TimeSpan.FromMinutes(options.Authentication.IdleMinutes);
    cookie.SlidingExpiration = false;
    cookie.EventsType = typeof(OwnerCookieEvents);
});
builder.Services.AddAuthorization(authorization =>
    authorization.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddAntiforgery(antiforgery =>
{
    antiforgery.HeaderName = CsrfTokens.Header;
    antiforgery.Cookie.Name = CsrfTokens.AntiforgeryCookie;
    antiforgery.Cookie.Path = "/";
    antiforgery.Cookie.HttpOnly = true;
    antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    antiforgery.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.Configure<MvcOptions>(mvc => mvc.Filters.AddService<ApiAntiforgeryFilter>(1000));
builder.Services.AddRateLimiter(limiter =>
{
    limiter.AddConcurrencyLimiter("owner-stylist", limit =>
    {
        limit.PermitLimit = 1;
        limit.QueueLimit = 0;
    });
    limiter.AddConcurrencyLimiter("owner-upload", limit =>
    {
        limit.PermitLimit = 2;
        limit.QueueLimit = 0;
        limit.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
    limiter.AddFixedWindowLimiter("owner-login", limit =>
    {
        limit.PermitLimit = options.Authentication.LoginAttempts;
        limit.Window = TimeSpan.FromSeconds(options.Authentication.LoginWindowSeconds);
        limit.QueueLimit = 0;
        limit.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limit.AutoReplenishment = true;
    });
    limiter.AddFixedWindowLimiter("owner-weather", limit =>
    {
        limit.PermitLimit = 8;
        limit.Window = TimeSpan.FromMinutes(1);
        limit.QueueLimit = 0;
        limit.AutoReplenishment = true;
    });
    limiter.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.HttpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
        await ApiProblems.WriteAsync(context.HttpContext, 429);
    };
});

await using var app = builder.Build();
if (ownerCommand)
{
    Environment.ExitCode = await OwnerCommand.RunAsync(app.Services, args[1], CancellationToken.None);
    return;
}
if (dataCommand)
{
    Environment.ExitCode = await DataCommand.RunAsync(app.Services, args);
    return;
}
// Controller contract generation must not initialize storage or create personal runtime files.
if (!documentGeneration) storage.Prepare();
await using var operationLock = documentGeneration ? null : storage.AcquireOperationLock();

app.UseExceptionHandler();
app.UseStatusCodePages(context =>
    ApiProblems.WriteAsync(context.HttpContext, context.HttpContext.Response.StatusCode));
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next(context);
});
if (!documentGeneration && options.BrowserRoot is string browserRoot) BrowserHost.Map(app, browserRoot);
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseAntiforgery();
app.MapControllers();
if (app.Environment.IsDevelopment())
    app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();

app.Logger.LogInformation("Provider modes: AI={Ai}; background={Background}; weather={Weather}. Cloud recognition remains gated by explicit configuration and consent.",
    options.Providers.Ai, options.Providers.Background, options.Providers.Weather);
await app.RunAsync();

static SocketsHttpHandler CreateProviderHandler() => new()
{
    AllowAutoRedirect = false, UseCookies = false, MaxConnectionsPerServer = 1,
    MaxResponseHeadersLength = 16, ConnectTimeout = TimeSpan.FromSeconds(10),
    MaxResponseDrainSize = 0,
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
};

public partial class Program { }
