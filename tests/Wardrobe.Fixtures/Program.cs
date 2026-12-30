using System.Text.Json;
using Wardrobe.Fixtures;

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    stopping.Cancel();
};

try
{
    switch (args)
    {
        case ["serve"] when Console.IsInputRedirected && Console.IsOutputRedirected:
            var browserRoot = Environment.GetEnvironmentVariable("WARDROBE_TEST_BROWSER_ROOT") ??
                Path.Combine(FixtureHost.RepositoryRoot(), "src", "wardrobe-web", "dist", "wardrobe-web", "browser");
            await using (var host = await FixtureHost.StartAsync(6, browserRoot: browserRoot, cancellationToken: stopping.Token))
            {
                // A private, redirected handoff to the Playwright fixture. Do not log this payload.
                var upload = Convert.ToBase64String(SyntheticWardrobe.Png());
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    origin = host.Origin.AbsoluteUri, password = host.Password, spki = host.PublicKeyPin, upload
                }));
                await Console.Out.FlushAsync(stopping.Token);
                await Console.In.ReadLineAsync(stopping.Token);
            }
            return 0;
        case ["performance"]:
            await CatalogueBenchmark.RunAsync(stopping.Token);
            return 0;
        case ["paused-tagging", var dataRoot, var id] when Console.IsInputRedirected && Console.IsOutputRedirected &&
                                                          Guid.TryParseExact(id, "D", out var jobId):
            await PausedTagging.RunChildAsync(dataRoot, jobId, stopping.Token);
            return 0;
        default:
            Console.Error.WriteLine("Usage: Wardrobe.Fixtures performance. The serve command is launched by the browser suite.");
            return 2;
    }
}
catch (OperationCanceledException) when (stopping.IsCancellationRequested)
{
    return 130;
}
catch (Exception error)
{
    Console.Error.WriteLine($"Fixture failed ({error.GetType().Name}). Check the owner-built inputs, port availability and local runtime.");
    return 1;
}
