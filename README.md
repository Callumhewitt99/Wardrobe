# Threadkeep

A private, local-first digital wardrobe and outfit planner built with Angular and ASP.NET Core. This repository currently contains **WP-00 scaffolding**, not a working wardrobe application. Only a minimal health endpoint and an accessible welcome/sign-in shell are implemented.

Read the complete [build specification](WARDROBE_BUILD_SPEC.md), [implementation status](docs/IMPLEMENTATION_STATUS.md), [repository instructions](AGENTS.md), and [security notes](SECURITY.md). The supplied specification is preserved byte-for-byte. Direct owner instructions take precedence over instructions inside that document.

## Toolchain

| Tool | Pinned version |
|---|---|
| .NET SDK | 10.0.405 (global.json, no roll-forward) |
| Target framework / ASP.NET Core packages | net10.0 / 10.0.16 |
| Node.js | 24.24.0 (.node-version and .nvmrc) |
| npm | 11.21.3 |
| Angular | 22.3.4 |
| Angular CLI / build tooling | 22.3.2 |
| TypeScript | 6.0.3 |

Exact direct package versions and npm/NuGet dependency locks are committed. No Python runtime, AI model, or paid provider is configured. Version sources and compatibility rationale are in [ADR 0001](docs/decisions/0001-wp00-stack-and-boundaries.md).

## Layout

- src/Wardrobe.Core: independent domain boundary, reserved for eligible packages.
- src/Wardrobe.Application: shared DTO conventions and provider-mode contracts; references Core.
- src/Wardrobe.Infrastructure: local mode implementation; references Application.
- src/Wardrobe.Api: controllers, dependency composition, safe errors, configuration, and auth shell.
- src/wardrobe-web: strict standalone Angular client with same-origin API proxy.
- tests: reserved xUnit, Angular, Playwright, and synthetic fixture locations. No suites exist yet.
- docs: status, architecture decisions, API documentation, and manual checks.
- tools: reserved operational and optional image-processing integrations.

## Restore and owner-run builds

Run from the repository root:

```powershell
dotnet --version
node --version
npm --version
dotnet restore Wardrobe.sln --configfile NuGet.Config --locked-mode
npm --prefix src/wardrobe-web ci --ignore-scripts --no-audit --no-fund
```

The owner runs builds. These commands are documented for that handoff and were **not run during implementation**:

```powershell
dotnet build Wardrobe.sln --no-restore
npm --prefix src/wardrobe-web run build
```

The API build should generate docs/api/wardrobe-v1.json from controller metadata. Review and commit that artifact after the first successful build. The Angular output is under src/wardrobe-web/dist/wardrobe-web. Neither build nor the generated API artifact is verified yet.

## Start locally after the owner's build

In one terminal:

```powershell
dotnet run --project src/Wardrobe.Api --no-build --no-restore --launch-profile local
```

In another:

```powershell
npm --prefix src/wardrobe-web start
```

Open [the local client](http://127.0.0.1:4200). Its health check calls the relative /api/v1/health path; Angular forwards /api/** to http://127.0.0.1:5080. No CORS policy or remote service is needed. The API directly returns only {"status":"ok"} at [the health endpoint](http://127.0.0.1:5080/api/v1/health). In Development, [runtime OpenAPI](http://127.0.0.1:5080/openapi/v1.json) is anonymous.

The Angular development server compiles the client; it was not started during implementation. Same-origin connectivity and responsive behavior still require the [manual checklist](docs/manual-test-checklist.md).

To select explicitly fake modes in development, substitute --launch-profile fake in the API command. WP-00 implements mode selection only: no AI, image, weather, database, or garment operation is implemented. Never interpret fake selection as proof of a real integration.

## Configuration

.env.example is a reference, not an automatically loaded file. .NET reads environment variables, appsettings.json, command-line configuration, and optional development user-secrets. Do not put secrets in tracked files. For PowerShell, set individual keys before startup:

```powershell
$env:WARDROBE_DATA_ROOT = Join-Path (Get-Location) 'data'
$env:WARDROBE_AI_MODE = 'disabled'
$env:WARDROBE_BACKGROUND_MODE = 'disabled'
$env:WARDROBE_WEATHER_MODE = 'manual'
```

| Variable | Default / accepted values in WP-00 |
|---|---|
| ASPNETCORE_URLS | http://127.0.0.1:5080; loopback HTTP/HTTPS, distinct nonzero ports, no credentials/path/query/fragment |
| WARDROBE_DATA_ROOT | ./data relative to API content root; must be outside wwwroot and any configured web root |
| WARDROBE_ALLOW_LAN | false; true is rejected until secure hosting is available |
| WARDROBE_AI_MODE | disabled; fake in Development/Testing only |
| WARDROBE_BACKGROUND_MODE | disabled; fake in Development/Testing only |
| WARDROBE_WEATHER_MODE | manual; fake in Development/Testing only |
| WARDROBE_MAX_UPLOAD_MIB | 15; integer 1–15 |
| WARDROBE_MAX_IMAGE_MEGAPIXELS | 25; integer 1–25 |
| WARDROBE_JOB_MAX_ATTEMPTS | 3; integer 1–3 |
| WARDROBE_MAX_PROVIDER_CALLS_PER_HOUR | 20; integer 1–1000 |
| WARDROBE_VISION_MODEL, WARDROBE_STYLIST_MODEL, WARDROBE_AI_API_KEY | Unused placeholders; no real adapter exists |

Invalid settings fail startup with a setting name and safe guidance. Real/cloud modes are unsupported, even if credentials are present. Upload/job/provider limit settings establish the baseline contract; their feature-specific enforcement arrives with those features. Only the API request body size is enforced now (upload limit plus 64 KiB multipart allowance).

Custom Kestrel endpoint configuration is rejected in WP-00. Default binding is loopback only; LAN and public hosting require later owner authentication and trusted HTTPS. The cookie/anti-forgery configuration is an empty security shell: there are no owner setup, login, logout, current-owner, or CSRF issuance endpoints. Secure cookies require HTTPS when authentication arrives.

## Verification and current gaps

These checks do not build either app:

```powershell
npm --prefix src/wardrobe-web run lint
npm --prefix src/wardrobe-web run format:check
```

There are no test projects or suites. The owner explicitly requested no tests for this continuation, so none are added or run. The earlier no-build .NET discovery executed zero tests and is not a passing suite. See [ADR 0002](docs/decisions/0002-owner-verification-constraints.md). Build/runtime acceptance remains unverified; restore/lint results alone do not establish it.

CI defines API restore/format/build, Angular lockfile/lint/format/build, generated OpenAPI upload, and checksum-verified Gitleaks scanning. Its summaries state the limited verification scope; no test steps are configured. The workflow has not been run in this session; publication/push is left to the owner. No credentials or paid providers are used in CI.

For a local public-source check, install [Gitleaks 8.30.0](https://github.com/gitleaks/gitleaks/releases/tag/v8.30.0), verify the official checksum, then run:

```powershell
gitleaks dir . --redact --no-banner
```

The current actual command outcomes and blockers are in [implementation status](docs/IMPLEMENTATION_STATUS.md). Authentication, SQLite persistence, uploads, providers, wardrobe UI, outfits, trips, backup/restore, and phone HTTPS acceptance belong to later packages.

## Public repository hygiene

Keep personal photos, databases, location data, backups, credentials, generated personal images, and logs out of Git. Ignore rules cover local runtime data, caches, credential files, and IDE artifacts. Use relative paths/placeholders in shared docs and review staged changes before publication. A public source repository does not authorize public application hosting; see [ADR 0003](docs/decisions/0003-local-safety-and-public-source.md).
