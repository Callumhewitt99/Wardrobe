# Local hosting and private owner setup

WP-00 through WP-02 were accepted by the owner. WP-03 adds recognition/review source; no runtime, provider compatibility, native image quality, OS-permission, database, certificate, or production acceptance is claimed. The owner requested no builds or tests during implementation.

See README for owner-run build, setup/reset, and HTTPS startup commands. Run owner commands and the API under the same operating-system account and DATA_ROOT. Owner commands require an interactive console, collect masked password input, and do not accept redirected input or password arguments. No registration or reset operation is reachable over HTTP.

DATA_ROOT must be a dedicated directory outside both wwwroot and any configured web root. Filesystem roots and application ancestors are rejected. First use requires an absent or empty directory; managed directories receive a .threadkeep-data marker. An unrelated nonempty directory is refused instead of having its permissions changed. Do not repurpose a photo library or home directory.

At actual startup/setup, the code applies owner-only Windows ACLs or Unix 0700 directories/0600 files and rejects symbolic links/reparse points. Managed contents are wardrobe.db, keys/, objects/, staging/, and the local setup lock. SQLite journals inherit the private directory boundary. Windows Data Protection keys use current-user DPAPI; Unix key protection relies on filesystem permissions. Host administrators remain trusted. Do not put this directory in the public source repository.

The database is created only by owner setup. Setup uses fresh-schema EnsureCreatedAsync and refuses an existing owner. It neither upgrades an existing schema nor deletes data. There are no migration, drop, automatic reset, or backup commands. Password reset updates the password/security stamp and revokes sessions transactionally.

Use a trusted development HTTPS certificate for local authentication. The https launch profile binds https://localhost:7080 plus the HTTP health endpoint on 5080. The local/fake profiles retain the anonymous HTTP preview; they cannot authenticate securely. Never disable certificate validation or send a password over HTTP. The current Angular UI remains a shell; its HTTP dev proxy is for health checks, not an authentication flow.

LAN/public binding remains disabled even though an auth backend now exists. Phone/LAN access needs later trusted HTTPS/reverse-proxy configuration, narrow firewall rules, owner opt-in, and actual-device review. No tunnel, router port, firewall change, deployment, or external integration is configured by this work.

Backup/restore, schema upgrades, full security review, Windows service hosting, and iPhone acceptance remain later work. Do not copy an active database as a claimed consistent backup, delete an existing data root to resolve a schema mismatch, or publish personal runtime files.

Recognition defaults to disabled. Real mode requires the owner to privately configure a compatible vision/structured-output model and key, review the [cloud-photo disclosure](recognition-and-review.md), and explicitly set WARDROBE_ALLOW_CLOUD_PHOTOS=true before restarting. This may send garment pixels to OpenAI and incur charges; metadata removal is not anonymization, and store:false does not eliminate all provider retention. No model is selected or live call made by this work. Browser consent/settings remains WP-09. The local invocation budget is durable but is not a monetary cap; retain provider-account spending controls. Disable HTTP body/header capture for provider requests and never log credentials, photo data URIs, or raw responses.

Existing databases additionally need the WP-03 suggestion job/generation/version/review mappings and ProviderCalls through a separate data-preserving schema process. No migration/upgrade was supplied or performed. Live model validation is a separately consented owner action, not a prerequisite silently run by an implementation session.

For WP-02, install the pinned native SkiaSharp assets on the host and retain the configured body/pixel/concurrency limits. A future reverse proxy must apply the same file limit plus multipart allowance. Do not expose objects/ or staging/ through a static file server. Existing WP-01 schemas require an explicit data-preserving update before the new pipeline is usable; no upgrade was provided or performed. See uploads-and-jobs.md for cleanup, reservations, leases, native timeout limitations, and unavailable background removal.
