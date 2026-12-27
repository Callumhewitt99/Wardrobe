namespace Wardrobe.Api.Configuration;

/// <summary>Validate all addresses before registering any listeners.</summary>
public static class LoopbackBinding
{
    public static IReadOnlyList<Uri> Read(IConfiguration configuration)
    {
        if (configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
            throw new InvalidOperationException("Use loopback URL configuration only; custom Kestrel endpoints are unavailable in WP-00.");

        var configuredUrls = configuration["urls"] ?? "http://127.0.0.1:5080";
        var addresses = configuredUrls.Split(';', StringSplitOptions.TrimEntries);
        var listeners = new List<Uri>();
        var ports = new HashSet<int>();

        foreach (var address in addresses)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || !uri.IsLoopback ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                uri.Port < 1 || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 ||
                uri.Query.Length != 0 || uri.Fragment.Length != 0)
                throw new InvalidOperationException("Local hosting requires loopback HTTP/HTTPS URLs with a nonzero port and no credentials, path, query, or fragment.");

            // ListenLocalhost binds both loopback interfaces; repeated ports would overlap.
            if (!ports.Add(uri.Port))
                throw new InvalidOperationException("Each loopback listener must use a different port.");

            listeners.Add(uri);
        }

        return listeners;
    }
}
