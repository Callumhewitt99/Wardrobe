using System.ComponentModel;
using System.Diagnostics;
using Wardrobe.Application.Images;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Infrastructure.Images;

/// <summary>Exchanges one bounded pixel frame and mask with a local, isolated inference process.</summary>
public sealed class LocalMaskProcess(LocalBackgroundRemovalOptions options)
{
    internal const int Edge = 320;
    private const int MaskLength = Edge * Edge;
    private static readonly TimeSpan ProcessBudget = TimeSpan.FromSeconds(45);
    private static readonly string WorkerPath = Path.Combine(AppContext.BaseDirectory, "image-processing", "segment.py");

    internal bool IsConfigured => IsAbsoluteFile(options.PythonPath) &&
        IsAbsoluteFile(options.ModelPath) && File.Exists(WorkerPath);

    internal static WardrobeRequestException ConfigurationRequired() => new(503, LocalBackgroundRemovalOptions.ConfigurationRequiredCode,
        "Set up the local background remover and its pinned model. The original image remains available.");

    internal async Task<byte[]> PredictAsync(ReadOnlyMemory<byte> rgb, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsConfigured) throw ConfigurationRequired();
        var start = new ProcessStartInfo
        {
            FileName = options.PythonPath!,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { "-I", "-B", "-u", WorkerPath, options.ModelPath! })
            start.ArgumentList.Add(argument);
        // Run the owner's interpreter without inheriting provider keys or Python search paths.
        start.Environment.Clear();
        if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("SystemRoot") is string systemRoot)
            start.Environment["SystemRoot"] = systemRoot;
        start.Environment["OMP_NUM_THREADS"] = "1";
        start.Environment["OPENBLAS_NUM_THREADS"] = "1";
        start.Environment["MKL_NUM_THREADS"] = "1";

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(ProcessBudget);
        var token = deadline.Token;
        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start()) throw ConfigurationRequired();
        }
        catch (Win32Exception) { throw ConfigurationRequired(); }

        using var cancelProcess = token.Register(static state => Stop((Process)state!), process);
        try
        {
            var output = ReadMaskAsync(process.StandardOutput.BaseStream, token);
            var discardDiagnostics = process.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
            var sent = WriteFrameAsync(process.StandardInput.BaseStream, rgb, token);
            try
            {
                await Task.WhenAll(output, discardDiagnostics, sent, process.WaitForExitAsync(token));
            }
            catch (IOException) when (process.HasExited && process.ExitCode != 0)
            {
                // A worker that stops before reading its frame may close the input pipe.
            }

            token.ThrowIfCancellationRequested();
            return process.ExitCode switch
            {
                0 => await output,
                10 => throw ConfigurationRequired(),
                11 => throw new WardrobeRequestException(422, "background_mask_inconclusive",
                    "No clear foreground could be separated. Keep the original or try another photo."),
                12 => throw new WardrobeRequestException(503, "background_processing_failed",
                    "The local background remover could not complete this image. The original remains available."),
                _ => throw InvalidMask()
            };
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            token.ThrowIfCancellationRequested();
            throw;
        }
        catch (IOException)
        {
            throw new WardrobeRequestException(503, "background_processing_failed",
                "The local background remover could not complete this image. The original remains available.");
        }
        finally { Stop(process); }
    }

    private static async Task WriteFrameAsync(Stream input, ReadOnlyMemory<byte> rgb, CancellationToken cancellationToken)
    {
        await using (input)
            await input.WriteAsync(rgb, cancellationToken);
    }

    private static async Task<byte[]> ReadMaskAsync(Stream output, CancellationToken cancellationToken)
    {
        await using (output)
        {
            var buffer = new byte[MaskLength + 1];
            var read = await output.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
            // A short response is expected for a worker that exits with a classified error.
            return buffer[..read];
        }
    }

    internal static WardrobeRequestException InvalidMask() => new(422, "background_mask_invalid",
        "The local remover returned an unusable mask. The original image remains available.");

    private static bool IsAbsoluteFile(string? path) => path is not null &&
        Path.IsPathFullyQualified(path) && File.Exists(path);

    private static void Stop(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
    }
}
