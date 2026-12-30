using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Security;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Security;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Fixtures;

public sealed record FixtureSettings(bool FakeAi = true, string VisionScenario = "valid",
    string StylistScenario = "valid", bool FakeWeather = false, int JobAttempts = 2, bool ConsentlessRealAi = false,
    LocalBackgroundFixture? LocalBackground = null);

public sealed record LocalBackgroundFixture(string PythonPath, string ModelPath);

public sealed class FixtureHost : IAsyncDisposable
{
    private readonly string root;
    private readonly X509Certificate2 certificate;
    private readonly string certificatePassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private readonly string apiAssembly;
    private readonly string? browserRoot;
    private readonly FixtureSettings settings;
    private Process? server;

    private FixtureHost(string apiAssembly, string? browserRoot, FixtureSettings settings)
    {
        this.apiAssembly = apiAssembly;
        this.browserRoot = browserRoot;
        this.settings = settings;
        certificate = CreateCertificate();
        root = Directory.CreateTempSubdirectory("wardrobe-release-").FullName;
        DataRoot = Path.Combine(root, "wardrobe");
        Origin = new Uri($"https://127.0.0.1:{AllocatePort()}/");
    }

    public string DataRoot { get; private set; }
    public Guid OwnerId { get; private set; }
    public string Password { get; private set; } = NewPassword();
    public Uri Origin { get; }
    public IReadOnlyList<ClothingItem> Garments { get; private set; } = [];
    public string PublicKeyPin => Convert.ToBase64String(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo()));

    public static async Task<FixtureHost> StartAsync(int wardrobeSize = 0, FixtureSettings? settings = null,
        string? browserRoot = null, CancellationToken cancellationToken = default)
    {
        var apiAssembly = RequiredFile(Environment.GetEnvironmentVariable("WARDROBE_TEST_API_DLL") ??
            Path.Combine(RepositoryRoot(), "src", "Wardrobe.Api", "bin", "Release", "net10.0", "Wardrobe.Api.dll"));
        if (browserRoot is not null)
            browserRoot = Path.GetDirectoryName(RequiredFile(Path.Combine(browserRoot, "index.html")));
        var fixture = new FixtureHost(apiAssembly, browserRoot, settings ?? new FixtureSettings());
        try
        {
            await fixture.InitialiseAsync(wardrobeSize, cancellationToken);
            await fixture.StartServerAsync(cancellationToken);
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    public HttpClient CreateClient()
    {
        var known = certificate.GetCertHash(HashAlgorithmName.SHA256);
        return new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            ServerCertificateCustomValidationCallback = (request, presented, _, errors) =>
                request.RequestUri is not null && Origin.IsBaseOf(request.RequestUri) &&
                (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None &&
                presented is not null && presented.GetCertHash(HashAlgorithmName.SHA256).AsSpan().SequenceEqual(known)
        })
        {
            BaseAddress = Origin,
            Timeout = TimeSpan.FromSeconds(135)
        };
    }

    public WardrobeDbContext OpenDatabase() => OpenDatabase(DataRoot, OwnerId);

    public WardrobeDbContext OpenDatabaseAs(Guid ownerId) => OpenDatabase(DataRoot, ownerId);

    internal static string FixtureAssembly() => RequiredFile(Environment.GetEnvironmentVariable("WARDROBE_TEST_FIXTURE_DLL") ??
        Path.Combine(RepositoryRoot(), "tests", "Wardrobe.Fixtures", "bin", "Release", "net10.0", "Wardrobe.Fixtures.dll"));

    public async Task<PausedTagging> PauseTaggingAsync(Guid garmentId, CancellationToken cancellationToken)
    {
        await StopAsync();
        var job = new ProcessingJob
        {
            OwnerId = OwnerId, ItemId = garmentId, Operation = ProcessingOperation.Tagging,
            MaxAttempts = 2, NextAttemptUtc = DateTime.UtcNow
        };
        await using (var database = OpenDatabase())
        {
            database.ProcessingJobs.Add(job);
            await database.SaveChangesAsync(cancellationToken);
        }
        return await PausedTagging.StartAsync(DataRoot, job.Id, cancellationToken);
    }

    public async Task StopAsync()
    {
        var process = server;
        if (process is null) return;
        await StopProcessAsync(process);
        process.Dispose();
        server = null;
    }

    public Task RestartAsync(CancellationToken cancellationToken) => StartServerAsync(cancellationToken);

    public async Task BackUpAndRestoreAsync(CancellationToken cancellationToken)
    {
        await StopAsync();
        var backup = Path.Combine(root, "snapshot");
        var restored = Path.Combine(root, "restored");
        await RunDataCommandAsync(["data", "backup", backup], cancellationToken);
        await RunDataCommandAsync(["data", "restore", backup, restored], cancellationToken);

        Password = NewPassword();
        await using (var database = OpenDatabase(restored, null))
        {
            await new OwnerAdministration(database, new PrivateDataDirectory(restored), new PasswordHasher<Owner>())
                .ResetPasswordAsync(Password, cancellationToken);
        }
        DataRoot = restored;
        await StartServerAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        try { await StopAsync(); }
        finally
        {
            certificate.Dispose();
            // Only remove the freshly allocated fixture directory after its process stops.
            if (server is null && Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    public static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "WARDROBE_BUILD_SPEC.md"))) return directory.FullName;
        throw new InvalidOperationException("Run the fixture from its owner-built repository output.");
    }

    private async Task InitialiseAsync(int size, CancellationToken cancellationToken)
    {
        var certificatePath = Path.Combine(root, "loopback.pfx");
        File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pkcs12, certificatePassword));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(certificatePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        var storage = new PrivateDataDirectory(DataRoot);
        using var setupPool = new SqliteConnection(storage.ConnectionString(create: true));
        try
        {
            await using var database = OpenDatabase(DataRoot, null);
            await new OwnerAdministration(database, storage, new PasswordHasher<Owner>())
                .SetupAsync("Fixture owner", Password, cancellationToken);
            OwnerId = await database.Owners.IgnoreQueryFilters().Select(owner => owner.Id).SingleAsync(cancellationToken);
        }
        finally { SqliteConnection.ClearPool(setupPool); }

        await using var seedDatabase = OpenDatabase();
        Garments = await SyntheticWardrobe.SeedAsync(seedDatabase, storage, OwnerId, size, cancellationToken);
    }

    private async Task StartServerAsync(CancellationToken cancellationToken)
    {
        if (server is not null) throw new InvalidOperationException("Stop the current fixture host before restarting.");
        var process = CreateProcess([]);
        server = process;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        using var health = CreateClient();
        while (!process.HasExited)
        {
            try
            {
                using var response = await health.GetAsync("api/v1/health", deadline.Token);
                if (response.StatusCode == HttpStatusCode.OK) return;
            }
            catch (HttpRequestException) when (!deadline.IsCancellationRequested) { }
            await Task.Delay(TimeSpan.FromMilliseconds(150), deadline.Token);
        }
        throw new InvalidOperationException($"The fixture API stopped during startup (exit {process.ExitCode}).");
    }

    private async Task RunDataCommandAsync(string[] arguments, CancellationToken cancellationToken)
    {
        using var process = CreateProcess(arguments);
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(40));
            await process.WaitForExitAsync(deadline.Token);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Fixture {arguments[1]} failed (exit {process.ExitCode}).");
        }
        finally { await StopProcessAsync(process); }
    }

    private Process CreateProcess(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(apiAssembly);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        RemoveAppEnvironment(start);
        start.Environment["DOTNET_ENVIRONMENT"] = "Testing";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        start.Environment["ASPNETCORE_URLS"] = Origin.GetLeftPart(UriPartial.Authority);
        start.Environment["Kestrel__Certificates__Default__Path"] = Path.Combine(root, "loopback.pfx");
        start.Environment["Kestrel__Certificates__Default__Password"] = certificatePassword;
        start.Environment["WARDROBE_DATA_ROOT"] = DataRoot;
        if (browserRoot is not null) start.Environment["WARDROBE_BROWSER_ROOT"] = browserRoot;
        start.Environment["WARDROBE_ALLOW_LAN"] = "false";
        start.Environment["WARDROBE_AI_MODE"] = settings.ConsentlessRealAi ? "real" : settings.FakeAi ? "fake" : "disabled";
        start.Environment["WARDROBE_ALLOW_CLOUD_PHOTOS"] = "false";
        start.Environment["WARDROBE_ALLOW_CLOUD_STYLING"] = "false";
        start.Environment["WARDROBE_ALLOW_CLOUD_TRIP_PLANNING"] = "false";
        start.Environment["WARDROBE_ALLOW_WEATHER_LOOKUP"] = "false";
        start.Environment["WARDROBE_WEATHER_MODE"] = settings.FakeWeather ? "fake" : "manual";
        start.Environment["WARDROBE_BACKGROUND_MODE"] = "fake";
        if (settings.LocalBackground is LocalBackgroundFixture background)
        {
            start.Environment["WARDROBE_BACKGROUND_MODE"] = "local";
            start.Environment["WARDROBE_BACKGROUND_PYTHON"] = background.PythonPath;
            start.Environment["WARDROBE_BACKGROUND_MODEL"] = background.ModelPath;
        }
        start.Environment["WARDROBE_FAKE_VISION_SCENARIO"] = settings.VisionScenario;
        start.Environment["WARDROBE_FAKE_STYLIST_SCENARIO"] = settings.StylistScenario;
        start.Environment["WARDROBE_JOB_MAX_ATTEMPTS"] = settings.JobAttempts.ToString(CultureInfo.InvariantCulture);

        var process = new Process { StartInfo = start };
        // Drain the child streams without sending credentials, paths or payloads to the report.
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        try
        {
            if (!process.Start()) throw new InvalidOperationException("The fixture API could not start.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return process;
        }
        catch { process.Dispose(); throw; }
    }

    internal static void RemoveAppEnvironment(ProcessStartInfo start)
    {
        var inherited = start.Environment.Keys.Where(key =>
            key.StartsWith("WARDROBE_", StringComparison.OrdinalIgnoreCase) ||
            key.StartsWith("ASPNETCORE_", StringComparison.OrdinalIgnoreCase) ||
            key.StartsWith("Kestrel", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("URLS", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("DOTNET_URLS", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("DOTNET_STARTUP_HOOKS", StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var key in inherited) start.Environment.Remove(key);
    }

    internal static async Task StopProcessAsync(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) when (process.HasExited) { }
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await process.WaitForExitAsync(deadline.Token);
    }

    internal static WardrobeDbContext OpenDatabase(string dataRoot, Guid? ownerId) =>
        new(DatabaseOptions(dataRoot), new FixtureOwner(ownerId), TimeProvider.System);

    internal static DbContextOptions<WardrobeDbContext> DatabaseOptions(string dataRoot)
    {
        var connection = new SqliteConnectionStringBuilder(new PrivateDataDirectory(dataRoot).ConnectionString()) { Pooling = false };
        return new DbContextOptionsBuilder<WardrobeDbContext>().UseSqlite(connection.ToString()).Options;
    }

    private static string RequiredFile(string path) => File.Exists(path) ? Path.GetFullPath(path) :
        throw new InvalidOperationException("Fixture inputs are missing. Use the owner-built API and browser output.");

    private static int AllocatePort()
    {
        using var reserve = new TcpListener(IPAddress.Loopback, 0);
        reserve.Start();
        return ((IPEndPoint)reserve.LocalEndpoint).Port;
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Wardrobe Fixture", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new("1.3.6.1.5.5.7.3.1") }, false));
        var now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddMinutes(-5), now.AddHours(4));
    }

    private static string NewPassword() => "Fixture-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
    private sealed record FixtureOwner(Guid? OwnerId) : ICurrentOwner;
}
