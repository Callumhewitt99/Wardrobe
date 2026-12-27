using Wardrobe.Application.Security;
using Wardrobe.Infrastructure.Security;

namespace Wardrobe.Api.Commands;

public static class OwnerCommand
{
    public static async Task<int> RunAsync(IServiceProvider services, string operation, CancellationToken cancellationToken)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("Owner commands require an interactive console. Password arguments and redirected input are not supported.");
            return 2;
        }
        try
        {
            string? displayName = null;
            if (operation == "setup")
            {
                Console.Write("Owner display name: ");
                displayName = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("A display name is required.");
            }
            else
            {
                Console.Write("This resets the owner password and signs out every session. Type RESET to continue: ");
                if (Console.ReadLine() != "RESET") return 2;
            }

            var password = ReadPassword("New password (12–128 characters): ");
            var confirmation = ReadPassword("Confirm password: ");
            if (!string.Equals(password, confirmation, StringComparison.Ordinal))
                throw new ArgumentException("The password confirmation did not match.");

            await using var scope = services.CreateAsyncScope();
            var administration = scope.ServiceProvider.GetRequiredService<OwnerAdministration>();
            if (operation == "setup")
                await administration.SetupAsync(displayName!, password, cancellationToken);
            else
                await administration.ResetPasswordAsync(password, cancellationToken);
            Console.WriteLine(operation == "setup" ? "Local owner created." : "Password reset. Existing sessions have been invalidated.");
            return 0;
        }
        catch (OwnerAlreadyConfiguredException)
        {
            Console.Error.WriteLine("An owner already exists. Use owner reset-password to change the password.");
            return 2;
        }
        catch (OwnerSetupRequiredException)
        {
            Console.Error.WriteLine("Run owner setup before resetting a password.");
            return 2;
        }
        catch (ArgumentException)
        {
            Console.Error.WriteLine("Check the display name and password requirements, and enter matching passwords.");
            return 2;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Owner operation cancelled.");
            return 2;
        }
        catch (Exception)
        {
            // Do not print provider/database exceptions, host paths, hashes, or credentials.
            Console.Error.WriteLine("Owner operation could not complete. Check the dedicated data directory, initialization state, and host permissions. Existing data has not been deliberately deleted.");
            return 1;
        }
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        var characters = new char[128];
        var length = 0;
        try
        {
            while (true)
            {
                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Escape) throw new OperationCanceledException();
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return new string(characters, 0, length);
                }
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (length > 0) characters[--length] = '\0';
                }
                else if (!char.IsControl(key.KeyChar) && length < characters.Length)
                    characters[length++] = key.KeyChar;
                else if (!char.IsControl(key.KeyChar))
                    throw new ArgumentException("The password exceeds 128 characters.");
            }
        }
        finally { Array.Clear(characters); }
    }
}
