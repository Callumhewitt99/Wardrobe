# Windows and iPhone hosting

## Windows loopback

Use the same standard Windows account for setup, password reset, backup, and the API process. Keep the published files separate from user data and let the account write only to its private data and logging locations. Set WARDROBE_DATA_ROOT to an absolute path. Use the README for the owner setup and development certificate steps. For an unattended instance, configure a trusted localhost certificate with a private key readable by the host account and supply certificate settings through protected host configuration. Keep private keys and passwords outside the repository. [Owner setup](../README.md#create-the-local-owner) · [Kestrel certificates](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/endpoints?view=aspnetcore-10.0)

After the owner builds the Angular production bundle and publishes the API, set WARDROBE_BROWSER_ROOT to the absolute path of the bundle’s browser directory containing index.html. From the published API directory, run:

```powershell
$env:ASPNETCORE_URLS = 'https://localhost:7080'
dotnet ./Wardrobe.Api.dll
```

Open https://localhost:7080. The production app serves the browser shell and its bundled assets over the same HTTPS origin as the API. The build directory contains public assets only. Keep OpenAPI development-only and cloud processing disabled unless separately configured by the owner. Confirm sign-in and refresh on a nested route before moving to unattended hosting.

To start after logon, a Task Scheduler task can run the same command with the published API directory as its working directory, under the same account and with its protected environment. Use one instance and keep log access private. Stop the task and disable automatic restarts before owner maintenance. Perform the first start and stop interactively on the target PC before scheduling. [Windows logon trigger](https://learn.microsoft.com/en-us/windows/win32/taskschd/logon-trigger-example--scripting-)

## Optional private Wi-Fi

Leave Kestrel on loopback and WARDROBE_ALLOW_LAN=false. After the owner opts in, use a separate HTTPS reverse proxy bound to a specific private LAN address. Use the same address in the phone’s URL and in the phone-facing certificate. Reserve the host’s address and restrict the firewall rule to the private profile, that listener, and the phone’s allowed address. Keep the router closed to inbound forwarding. The proxy must verify Kestrel’s certificate for localhost. Configure request limits to permit the configured multipart upload with its small framing allowance, and keep body, header, and query logging off.

This Caddyfile example uses a documentation-only IP. Replace both occurrences with the host’s private address and the trust-pool path with an owner-installed public certificate or issuing CA PEM for the Kestrel endpoint. Keep the proxy CA’s private files under its host account. [Caddy binding](https://caddyserver.com/docs/caddyfile/directives/bind) · [Caddy upstream TLS](https://caddyserver.com/docs/caddyfile/directives/reverse_proxy)

```caddyfile
{
    admin off
    auto_https disable_redirects
}

https://192.0.2.10 {
    bind 192.0.2.10
    tls internal
    reverse_proxy https://localhost:7080 {
        header_up Host localhost:7080
        transport http {
            tls_server_name localhost
            tls_trust_pool file ./localhost-upstream-trust.pem
        }
    }
}
```

Install only the public root of the phone-facing CA on the phone. Verify it came from the owner’s proxy and enable trust under Settings → General → About → Certificate Trust Settings if the profile was installed manually. In Safari, the actual private address must open with a valid certificate. Stop and fix trust or the address if Safari warns about the certificate. Remove the added trust/profile when retiring this setup. [Caddy local HTTPS](https://caddyserver.com/docs/automatic-https) · [Apple certificate trust](https://support.apple.com/en-us/102390)

## Owner device checklist

- Confirm the destination is reachable only from the chosen private network and permitted phone. Check that the API continues to listen only on loopback.
- In iPhone Safari, sign in over trusted HTTPS, refresh a nested page, and sign out. Confirm private images and mutations require the authenticated session and that expiry returns to sign-in.
- Upload a small synthetic JPEG through camera capture and through the photo library. Confirm orientation, original/thumbnail display, manual review, and recovery from a network interruption. Try an unsupported format such as HEIC when iOS provides the original and confirm the conversion guidance.
- Check narrow layout, safe areas, touch and keyboard focus, and packing state after reload. Note iOS version, browser, TLS path and outcome in the release review without recording private addresses or images in Git.

No listener, device, certificate, or firewall was configured or exercised for this handoff. [Release readiness](release-readiness.md)
