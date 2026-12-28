using Wardrobe.Api.Configuration;
using Wardrobe.Application.Security;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Api.Commands;

public static class DataCommand
{
    public static bool IsValid(string[] arguments) =>
        arguments is ["data", "backup", _] or ["data", "restore", _, _];

    public static async Task<int> RunAsync(IServiceProvider services, string[] arguments)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            var options = services.GetRequiredService<WardrobeOptions>();
            var environment = services.GetRequiredService<IWebHostEnvironment>();
            var roots = new[] { Path.Combine(environment.ContentRootPath, "wwwroot"), environment.WebRootPath, options.BrowserRoot };
            foreach (var location in arguments.Skip(2))
            {
                var fullPath = Path.GetFullPath(location);
                if (roots.Any(root => !string.IsNullOrWhiteSpace(root) && DataBackup.Overlaps(root, fullPath)))
                    throw new InvalidOperationException("Backup and restore locations must stay outside web roots.");
            }

            await using var scope = services.CreateAsyncScope();
            var backup = scope.ServiceProvider.GetRequiredService<DataBackup>();
            if (arguments[1] == "backup")
            {
                await backup.CreateAsync(arguments[2], cancellation.Token);
                Console.WriteLine("Backup saved. Keep it in private storage.");
            }
            else
            {
                await backup.RestoreAsync(arguments[2], arguments[3], cancellation.Token);
                Console.WriteLine("Restore verified in the new directory. Point DATA_ROOT to it and run owner reset-password before starting the app.");
            }
            return 0;
        }
        catch (OwnerSetupRequiredException)
        {
            Console.Error.WriteLine("A configured owner database is required. Check DATA_ROOT.");
            return 2;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("The data operation was cancelled.");
            return 130;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("The data operation failed. Stop writers, use a new private destination, and check permissions, disk space and backup compatibility.");
            return 1;
        }
        finally { Console.CancelKeyPress -= cancel; }
    }
}
