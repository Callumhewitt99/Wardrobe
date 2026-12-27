# ADR 0005: WP-01 owner identity, private SQLite, and explicit initialization

Date: 2026-12-27
Status: Accepted by owner; builds/tests/runtime checks not executed

The owner accepted WP-00 and explicitly requested WP-01 on a new branch with no builds or tests. Continue from accepted commit 0ec6ed3 on wp-01-owner-auth without requiring a main-branch merge first. This direct instruction supersedes the earlier package gate; it is not evidence that any unrun WP-00 check passed.

Use EF Core SQLite and Microsoft.Extensions.Identity.Core **10.0.16**, verified from public NuGet release metadata and locked in source. Core remains independent of EF/HTTP. Application defines current-owner/authentication contracts and the concurrency exception; Infrastructure owns EF, the framework password hasher, owner administration, sessions, and private paths; Api owns cookies, CSRF, rate limits, transport checks, controllers, and console prompts.

Preserve the [normative data model](../../WARDROBE_BUILD_SPEC.md#5-data-model-normative-logical-schema), with owner preference fields on Owner. Add OwnerId to dependent rows and composite owned foreign keys. Query filters and write guards use the authenticated owner; identity bypasses are explicit and confined to infrastructure. Do not claim multi-tenancy.

Persist revocable sessions in a separate OwnerSessions table. Protected cookies contain only owner/session IDs. Validate the session, expiry, and owner security stamp on each authenticated request. Logout removes that session; local password reset rotates the stamp and removes all sessions transactionally. Sliding idle renewal is coordinated with the database record rather than trusting an unrevocable cookie alone.

Use ASP.NET Core's established [cookie authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0), password hashing, [antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0), and [Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0). Keep Secure/HttpOnly/SameSite Strict session and antiforgery cookies. Authentication endpoints require HTTPS. CSRF tokens include session-bound additional data and a readable XSRF-TOKEN cookie for Angular. Login/logout expire prior CSRF cookies and signal X-CSRF-Refresh: required; the client obtains fresh tokens in a separate GET after the browser applies the identity change.

Use a process-wide fixed-window login attempt budget (default 5/minute), including successful and malformed attempts. No IP/proxy header can expand the budget. It is intentionally process-local and resets on restart; P0 runs one API instance. Do not add public registration, password reset, default credentials, account scraping, or external identity providers.

The direct migration exclusion remains active. Provide a host-only interactive owner setup command using [EnsureCreatedAsync](https://learn.microsoft.com/en-us/ef/core/managing-schemas/ensure-created) for a fresh schema, and a reset-password command with explicit confirmation and masked input. No application-startup schema initialization, Migrate, EnsureDeleted, upgrades, or drop/recreate path. EnsureCreated is not a migration substitute for upgrades; existing-schema evolution needs a separate data-preserving decision.

DATA_ROOT must be dedicated, outside web roots, and neither a filesystem root nor an application ancestor. Refuse unmarked nonempty directories and symlink/reparse paths. Apply host-only permissions to managed directories/files (Windows ACLs; Unix 0700/0600), persist key material privately, and use current-user DPAPI on Windows. Other platforms rely on OS file permissions for key confidentiality. OpenAPI generation skips runtime directory initialization.

No tests, test harness, migrations, application startup, owner setup/reset, database writes, certificate trust changes, builds, deployments, or real provider calls are executed in this session. Generated OpenAPI, actual authentication, OS permissions, and database acceptance remain for the owner. No downstream package starts without acceptance of WP-01.
