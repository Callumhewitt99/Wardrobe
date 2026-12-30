# Threadkeep

A private, local-first digital wardrobe and outfit planner built with Angular and ASP.NET Core. **WP-00 through WP-10, the WP-11 browser installation slice, and the WR-04 local background removal implementation are accepted.** Target-host release evidence remains outstanding. [Release readiness](docs/release-readiness.md)

Read the unchanged [build specification](WARDROBE_BUILD_SPEC.md), [implementation status](docs/IMPLEMENTATION_STATUS.md), [schema](docs/schema.md), [API contract](docs/api/README.md), [repository instructions](AGENTS.md), and [security notes](SECURITY.md). Direct owner instructions take precedence over instructions in the specification.

## Toolchain and architecture

| Tool | Pinned version |
|---|---|
| .NET SDK | 10.0.405 (global.json, no roll-forward) |
| Target framework / ASP.NET Core / EF Core / Identity packages | net10.0 / 10.0.16 |
| Node.js / npm | 24.24.0 / 11.21.3 |
| Angular / CLI and build tooling | 22.3.4 / 22.3.2 |
| TypeScript | 6.0.3 |
| Local image processing | SkiaSharp / headless Linux native assets 4.159.0 |

Exact direct versions and NuGet/npm locks are tracked. No Python, live AI/weather provider, or paid model is configured.

Core has no HTTP/EF/filesystem dependency. Application references Core and defines contracts. Infrastructure references Application and owns EF/SQLite, private storage paths, password hashing, and identity services. Api composes those services and implements controllers, cookie/CSRF handling, rate limits, and local owner commands. The strict standalone Angular app uses typed relative /api requests and an owner-run HTTPS development proxy.

## Restore and owner-run builds

From the repository root:

```powershell
dotnet restore Wardrobe.sln --configfile NuGet.Config --locked-mode
npm --prefix src/wardrobe-web ci --ignore-scripts --no-audit --no-fund
```

The owner runs builds. Neither of these commands was run during implementation:

```powershell
dotnet build Wardrobe.sln --no-restore
npm --prefix src/wardrobe-web run build
```

The API build emits docs/api/wardrobe-v1.json from controllers. Review/commit the generated artifact after building. No current generated contract, compilation, initialization, or runtime success is claimed yet. Tests and migrations are excluded by owner instruction.

## Create the local owner

After the owner's API build, use an interactive terminal under the same operating-system account that will run the API:

```powershell
$env:WARDROBE_DATA_ROOT = Join-Path (Get-Location) 'data'
dotnet run --project src/Wardrobe.Api --no-build --no-restore --no-launch-profile -- owner setup
```

The command prompts for a display name and a hidden password/confirmation. Use 12–128 characters, with no control characters. Password arguments and redirected input/output are refused. There are no default credentials or public registration endpoint.

Use a dedicated empty/absent data directory outside web roots. The command initializes a fresh SQLite schema and creates the one owner. It refuses to overwrite an existing owner, never drops a database, and does not upgrade an existing schema. Do not delete existing data as a schema workaround. See [ADR 0005](docs/decisions/0005-wp01-owner-authentication.md) for the fresh-schema decision and migration exclusion.

For an intentional password change:

```powershell
dotnet run --project src/Wardrobe.Api --no-build --no-restore --no-launch-profile -- owner reset-password
```

Type RESET when prompted, then enter and confirm the new password privately. Reset preserves wardrobe data, rotates the owner's security stamp, and revokes all sessions transactionally. This command has not been executed during implementation.

## Run the API with trusted local HTTPS

The owner can establish local certificate trust, then use the HTTPS profile:

```powershell
dotnet dev-certs https --trust
dotnet run --project src/Wardrobe.Api --no-build --no-restore --launch-profile https
```

These are owner-run actions, not actions performed by this session. Keep the same WARDROBE_DATA_ROOT value. The API listens on [trusted local HTTPS](https://localhost:7080), with [anonymous HTTP health](http://127.0.0.1:5080/api/v1/health). In Development, [OpenAPI](https://localhost:7080/openapi/v1.json) describes the controllers. Authentication requires HTTPS; never disable certificate validation or transmit a password to the HTTP port.

The local and fake launch profiles still provide anonymous HTTP preview endpoints and cannot authenticate over HTTP. The optional https-fake profile uses the same HTTPS addresses with explicitly fake adapters, for owner-run review without cloud calls. Fake suggestions are uncertain development data, not image analysis. LAN/public binding remains disabled.

## Run the browser frontend with trusted HTTPS

After the owner's builds and API startup, create a dedicated .local-certs directory under the repository root and restrict access to your OS account before exporting a development key. The directory and PEM/key files are ignored; they must never be published. The following commands are owner-run setup, not commands performed by this session:

```powershell
New-Item -ItemType Directory -Force .local-certs
dotnet dev-certs https --trust
dotnet dev-certs https --export-path .local-certs/localhost.pem --format PEM --no-password
$env:NODE_EXTRA_CA_CERTS = Join-Path (Get-Location) '.local-certs/localhost.pem'
npm --prefix src/wardrobe-web start
```

The PEM export creates localhost.pem and a plaintext localhost.key for this local development server only. Use protected local permissions; this is not production certificate management. Follow official [.NET certificate guidance](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs). Node reads [extra certificate trust](https://nodejs.org/docs/latest-v24.x/api/cli.html#node_extra_ca_certsfile) at process start; use the same certificate as the API and restart npm after changing it. Never disable TLS validation.

Open [the secure client](https://localhost:4200). Its relative /api/** requests proxy to https://localhost:7080 with certificate verification enabled, so cookies and CSRF stay on one browser origin. Use localhost consistently. Browser trust and Node proxy trust both need to work. No certificate was exported/trusted and no server/browser was started during implementation.

For the password-disabled HTTP notice, use npm --prefix src/wardrobe-web run start:preview. Both development-server commands compile the client and are left for the owner. Use the published bundle on the API’s loopback HTTPS origin for local release hosting. [Browser development](docs/browser-wardrobe.md) · [Release hosting and optional phone access](docs/windows-and-phone.md)

## Authentication contract

- GET /api/v1/auth/csrf returns requestToken/headerName and sets Secure CSRF cookies.
- POST /api/v1/auth/login accepts JSON {password} plus X-XSRF-TOKEN and the CSRF cookie; successful login sets a Secure, HttpOnly, SameSite Strict session cookie.
- GET /api/v1/auth/me returns only the owner ID, display name, timezone, and currency, after validating the SQLite session.
- POST /api/v1/auth/logout requires authentication/CSRF, deletes the current session, and clears cookies.
- After login/logout, fetch /auth/csrf again before the next mutation; X-CSRF-Refresh: required signals that the old cookies/tokens were invalidated.
- Invalid CSRF returns 403/csrf_invalid, invalid credentials return generic 401/invalid_login, and login throttling returns 429. There is no public reset/setup/signup endpoint.

See [API documentation](docs/api/README.md) for cookie, token, status, and concurrency conventions. Do not send credentials in command-line examples, URLs, logs, or public issues.

## Configuration

.env.example is a reference, not an automatically loaded file. Set environment variables in the shell or use protected host configuration. DATA_ROOT defaults to ./data relative to the API content root; an explicit absolute value avoids differences between working directories.

| Variable | Default / allowed values |
|---|---|
| ASPNETCORE_URLS | http://127.0.0.1:5080; loopback HTTP/HTTPS with distinct nonzero ports, no credentials/path/query/fragment |
| WARDROBE_DATA_ROOT | ./data; dedicated, outside web roots, not a filesystem root or application ancestor |
| WARDROBE_BROWSER_ROOT | Blank. Optional public browser build directory for same-origin HTTPS hosting. |
| WARDROBE_ALLOW_LAN | false; true remains rejected |
| WARDROBE_SESSION_IDLE_MINUTES | 30; integer 5–1440 |
| WARDROBE_LOGIN_ATTEMPTS | 5; integer 1–20 per process/window |
| WARDROBE_LOGIN_WINDOW_SECONDS | 60; integer 10–3600 |
| WARDROBE_AI_MODE | disabled; fake in Development/Testing; real requires credentials/model/cloud consent |
| WARDROBE_BACKGROUND_MODE | disabled. local enables an owner-configured CPU processor. fake simulates unavailable processing in Development/Testing. |
| WARDROBE_BACKGROUND_PYTHON / WARDROBE_BACKGROUND_MODEL | Blank. Local mode uses absolute paths to the Python executable and pinned u2netp.onnx file. |
| WARDROBE_WEATHER_MODE | manual. fake is restricted to Development/Testing. openmeteo requires explicit host consent. |
| WARDROBE_ALLOW_WEATHER_LOOKUP | false. Set true separately to permit Open-Meteo lookups in openmeteo mode. |
| WARDROBE_WEATHER_CACHE_MINUTES | 30. Integer 5–120. |
| WARDROBE_MAX_UPLOAD_MIB | 15; integer 1–15 |
| WARDROBE_MAX_IMAGE_MEGAPIXELS | 25; integer 1–25 |
| WARDROBE_JOB_MAX_ATTEMPTS | 3; integer 1–3 |
| WARDROBE_MAX_PROVIDER_CALLS_PER_HOUR | 20; integer 1–1000; durable rolling hourly external invocation budget |
| WARDROBE_VISION_MODEL / WARDROBE_AI_API_KEY | Blank; real recognition requires a privately configured compatible model/key |
| WARDROBE_ALLOW_CLOUD_PHOTOS | false; explicit host-owner consent required for real recognition |
| WARDROBE_FAKE_VISION_SCENARIO | valid; also invalid, timeout, unavailable; Development/Testing only |
| WARDROBE_STYLIST_MODEL | Blank. Cloud styling requires an owner-selected model that supports strict structured output. |
| WARDROBE_ALLOW_CLOUD_STYLING | false. Separate host-owner consent for text styling. |
| WARDROBE_ALLOW_CLOUD_TRIP_PLANNING | false. Optional trip assistance also requires available real text styling. |
| WARDROBE_STYLIST_CANDIDATES_PER_SLOT | 8. Integer 1–12. |
| WARDROBE_STYLIST_CANDIDATE_LIMIT | 60. Integer 18–60, including locks. |
| WARDROBE_FAKE_STYLIST_SCENARIO | valid, invalid-id, duplicate-slot, timeout or no-result. Development/Testing only. |

Real recognition sends a sanitized, downscaled garment photo to OpenAI and may incur charges. Models, keys and consent default to unset or off. The authenticated Settings page shows configured modes, effective modes and consent flags. Provider configuration changes require updating protected host settings and restarting. Review the data handling terms before opting in. [Recognition privacy](docs/recognition-and-review.md)

The runtime prepares private directories/permissions but does not initialize the schema. The owner setup command alone uses fresh-schema initialization. Windows keys use current-user DPAPI and host-only ACLs; Unix uses 0700 directories/0600 managed files. Symbolic links/reparse paths and unrelated nonempty directories are refused. See [deployment notes](docs/deployment.md).

## Verification and public-source hygiene

Release verification includes an xUnit integration suite, Chromium end-to-end cases, and a runnable synthetic performance fixture. The coverage includes job and plan recovery, corrupt backup rejection, and an opt-in check for the installed WR-04 model. Build, test and target-host performance results are pending. [Owner-run commands and coverage](docs/release-verification-suite.md) · [Implementation status](docs/IMPLEMENTATION_STATUS.md)

WP-09 also reviews dependency advisories and documents owner-run release checks. [Release readiness](docs/release-readiness.md)

Keep personal photos, databases, locations, backups, credentials, key rings, generated images, and logs out of Git. Ignore rules cover local data/caches/IDE artifacts; review staged files before publishing. This public source repo does not authorize public application hosting. [Implementation status](docs/IMPLEMENTATION_STATUS.md) records actual checks, remaining owner actions, and the next package gate.

## Wardrobe/upload backend

WP-02 adds owner-scoped catalog/search/filter pagination, detail/edit/approve, archive/restore, job status/retry, authenticated image streaming, and multipart upload with durable 24-hour idempotency. An actual API runtime starts one leased SQLite-backed worker; owner commands and OpenAPI generation do not start it. Metadata saves remain authoritative and image/tagging jobs do not overwrite them.

Uploads accept one still JPEG/PNG/WebP with an optional name and UUID Idempotency-Key, under the documented byte/pixel/edge limits. The full-size Original is a sanitized, oriented sRGB PNG, and thumbnails preserve aspect ratio up to 480 pixels. Configured local background removal adds a separate transparent PNG. [Uploads and jobs](docs/uploads-and-jobs.md) · [API contract](docs/api/README.md)

**Existing databases need a data-preserving schema update** for the WP-02 idempotency/job changes and WP-03 suggestion/usage definitions. Migrations and upgrades are excluded from this work. EnsureCreated does not upgrade an existing database; do not delete user data to resolve the mismatch. The fresh-model setup path includes the new definitions but has not been run. True background removal and runtime/native quality verification remain open integration gates.

WP-03 adds disabled/fake/opt-in real recognition, strict schema/uncertainty validation, separate versioned suggestions, manual approval/correction/discard, and metadata-only provider usage with durable hourly limits. Real recognition uses only a sanitized 1024-pixel PNG. Approval rejects stale proposals and explicit owner corrections win. The [recognition handoff](docs/recognition-and-review.md) records consent, privacy, bounds, retry semantics, and deferred live verification.

WP-04 adds the browser workflows and responsive sidebar/bottom navigation. The sequential upload queue holds at most twenty entries/150 MiB in memory, freezes keys/photo/name on first attempt, and reuses them for explicit retries. Detail polling preserves dirty forms and stale saves retain edits until an explicit reload. Photos fall back to Original/text. Closing, reloading or signing out loses unsaved queue state. Inspect the wardrobe before selecting interrupted photos again.

WP-05 generates complete outfit proposals from eligible wardrobe garments, preserves locks and returns a labelled rule-based option when cloud styling is off or unavailable. Explicit saves recheck current eligibility. Wear events keep the original garment IDs when a saved outfit changes or is removed. Cloud styling is optional, sends text and a bounded candidate list, and shares the hourly invocation limit with recognition. It requires separate host consent and private configuration. The owner-run setup and remaining schema/provider verification are documented. [Stylist and outfit handoff](docs/stylist-and-outfits.md)

WP-06 adds the Stylist and Saved looks screens. Generate from an occasion, keep or skip wardrobe pieces while regenerating, and save a complete option. Open a saved look to edit its name and notes, record a wear date, or remove it while retaining past wear snapshots. [Browser stylist handoff](docs/browser-stylist.md)

WP-07 adds inclusive trips of up to 14 days, per-day and evening activities, manual weather, plan generation and a packing checklist with garment use dates. Regeneration preserves manual entries and packed flags for retained garments. Optional real trip assistance requires separate host consent and uses the existing stylist provider quota. [Trip planning handoff](docs/trip-planning.md)

WP-08 adds the Trips browser workflow. Create a trip, edit activities and manual weather by day, generate outfit boards, and check off wardrobe pieces and manual extras. Replacing outfits and removing planned dates require confirmation. The browser reads packed state from the server after a reload. [Browser trips handoff](docs/browser-trips.md)

## Wardrobe and trip enhancements

WP-10 adds garment favourites, batch laundry updates, and per-garment wear counts and cost per wear. Trip weather is optional and requires host opt-in plus an explicit lookup. Saved manual weather takes precedence. The favourites field adds a P1 schema requirement for existing WP-09 data. [Usage and compatibility](docs/wardrobe-enhancements.md)

## Install Threadkeep as a web app

On supported browsers, open Threadkeep at its trusted HTTPS address and use the browser’s install or Home Screen command. The installed app connects to the same private host. [Installation guide](docs/install-web-app.md)

## Local background removal

Local mode uses an owner-installed CPU model to create a transparent PNG beside the sanitized original. When available, the existing image worker queues it for new uploads and allows retry for older garments. [Owner setup and recovery](docs/background-removal.md)

## Backup and recovery

Stop the app and use the host-only data command to snapshot the SQLite database and referenced images. Restore into a new directory, explicitly select it as the data root, and reset the owner password before restarting. Keep the backup private and outside the repository. [Backup and restore manual](docs/backup-and-restore.md)
