# Implementation status

Last updated: 2026-12-27
Target release: P0
Active branch: wp-01-owner-auth, based on accepted WP-00 commit 0ec6ed3

| Package | Status | Owner/branch | Evidence / blocker |
|---|---|---|---|
| WP-00 | Accepted by owner | wp-00-foundation | Owner explicitly accepted WP-00 and authorized WP-01. Commits b71f34f and 0ec6ed3; no unrun acceptance check is represented as passing. |
| WP-01 | Accepted by owner | wp-01-owner-auth | Owner explicitly accepted WP-01 and authorized committing it and starting WP-02. No unrun build/test/runtime check is represented as passing. |
| WP-02 | Authorized — not started | — | Start on a new branch after the accepted WP-01 commit. |
| WP-03 | Not started | — | Depends on WP-02. |
| WP-04 | Not started | — | Depends on WP-02 and WP-03 contracts. |
| WP-05 | Not started | — | Depends on WP-01, WP-02, WP-03. |
| WP-06 | Not started | — | Depends on WP-04 and WP-05. |
| WP-07 | Not started | — | Depends on WP-05. |
| WP-08 | Not started | — | Depends on WP-04 and WP-07. |
| WP-09 | Not started | — | Depends on WP-01 through WP-08. |
| WP-10 | Not started | — | Requires accepted P0 release. |
| WP-11 | Not started | — | Requires accepted P0 release and separate approval. |

## WP-01 handoff

- Package/requirements: WP-01; WR-08 ownership/authentication/data foundations; source groundwork for T01, T16, T22 only. No test or runtime acceptance is claimed.
- Authorization: owner accepted WP-00 and requested this package on a new branch with no builds or tests. The standing migration exclusion remains active. No main-branch merge, push, publication, deployment, or paid integration was performed.
- Data: independent Core entities/controlled values for all normative records; preference fields on Owner; added OwnerSessions operational table. Infrastructure maps SQLite, compound owner foreign keys, unique indexes, JSON/string enums, calendar dates, UTC instants, and integer minor-unit money.
- Ownership: request-derived current owner; global EF query filters; write guards and immutable OwnerId; explicit internal identity-only bypasses; owner-scoped version checks and EF write-conflict mapping to 409/stale_version.
- Identity: host-only interactive setup/reset, framework password hashing, one-owner database constraint, server-revocable sessions, security-stamp validation, idle expiry/renewal, generic login failure, process-local login limiter.
- API: GET /api/v1/auth/csrf; POST /auth/login; POST /auth/logout; GET /auth/me. Auth transport requires trusted HTTPS. Session/antiforgery cookies are Secure/HttpOnly/SameSite Strict. Unsafe controllers validate CSRF and return 403 on failure.
- CSRF: request token/header response and Angular-readable XSRF-TOKEN cookie; tokens bound to the active session. Login/logout clear old CSRF cookies and require a separate GET after the identity change, signaled by X-CSRF-Refresh: required.
- Private paths: dedicated directory marker, web-root/application-ancestor/root checks, private OS permissions, symlink/reparse rejection, strict opaque object-key resolver, private persistent Data Protection keys with current-user Windows DPAPI. No media serving/upload implemented.
- Initialization: owner setup alone uses fresh-schema EnsureCreatedAsync. API connections are ReadWrite; no startup schema creation, migrations, upgrades, drops, or destructive resets. Existing-schema evolution is a known follow-up decision, not implemented.
- Scope boundaries: browser login/wardrobe UI remains WP-04; CRUD/uploads/jobs remain WP-02; no real/fake provider operations added; no personal fixtures or account data collected by this session.
- Changed areas: Core/Entities; Application/Security and concurrency contract; Infrastructure/Persistence, Security, Storage and package locks; Api commands/controllers/security/config/composition/errors/HTTPS profile; README/security/schema/API/deployment/manual documentation and ADR 0005.
- Documentation: [schema](schema.md), [API](api/README.md), [deployment](deployment.md), [ADR 0005](decisions/0005-wp01-owner-authentication.md).
- Owner acceptance: WP-01 was explicitly accepted, with instructions to commit it and start WP-02 on a new branch without builds or tests. This acceptance does not imply unrun verification passed.

## Actual verification for WP-01

| Command / action | Actual result |
|---|---|
| git status / branch / history / instruction/spec inspection | Clean starting tree; created wp-01-owner-auth from accepted 0ec6ed3. |
| Public NuGet metadata | EF Core SQLite and Microsoft.Extensions.Identity.Core 10.0.16 verified before selection. Official cookie, antiforgery, EF/query-filter/concurrency, initialization, and Data Protection documentation consulted. |
| dotnet restore Wardrobe.sln --configfile NuGet.Config --packages .nuget/packages --disable-parallel | Exit 0; all four projects restored; affected NuGet locks updated. |
| dotnet restore Wardrobe.sln --configfile NuGet.Config --packages .nuget/packages --locked-mode | Exit 0; all four projects restored using the updated locks. No build/test command executed. |
| Installed .NET/EF reference API inspection | Confirmed Data Protection DPAPI, antiforgery additional data, JSON writer, Kestrel configuration, filter registration, EF converter/concurrency APIs, and filesystem ACL references. This is source review, not compilation. |
| git diff --check | A trailing blank line in Program.cs was corrected. Subsequent check passed; lockfile line-ending notices are informational. |
| Builds, tests, migrations, application/CLI startup, database initialization | Not run, per owner instructions. No owner/password or private runtime directory was created by executing this implementation. |
| Generated OpenAPI / cookie / CSRF / ACL / SQLite behavior | Not executed; owner verification pending. |
| GitHub Actions | Not triggered; no result claimed. |
| Final source/config inspection | 97 source/docs files inspected (excluding the unchanged imported specification); 15 JSON and six project/config XML files parsed; four inward project-reference directions preserved; no personal host paths/names or non-Markdown trailing whitespace found. |
| Gitleaks 8.30.0 dir . --redact --no-banner | Exit 0; no leaks found in the current working files. |

These are dependency/source checks only. No verification script or automated test suite is added, and they do not establish compilation, database behavior, or runtime security acceptance.

## Owner handoff / remaining limitations

1. Build the solution using README's owner-run command; review/commit generated docs/api/wardrobe-v1.json. Compilation and controller contract generation remain unverified.
2. In a real interactive console, use a dedicated empty data root and run owner setup under the API's OS account. Setup, SQL constraints/date round trips/concurrency, and OS permissions have not been exercised here.
3. Establish trusted local HTTPS, then review the auth/CSRF/session/rate-limit flow manually if desired. No runtime result is implied by source inspection or package restore.
4. Tests, fixtures, integration harness, and migrations are intentionally omitted. Original specification criteria relying on them are not claimed satisfied.
5. Fresh-schema bootstrap does not upgrade existing schemas. Plan a data-preserving upgrade before later schema changes; never delete user data as a workaround.
6. The frontend is still a shell with an HTTP health proxy. Do not interpret it as a working browser authentication/wardrobe flow.
7. LAN/public hosting, backup/restore, image processing, live providers, performance, and device acceptance remain later packages.

## Prior accepted WP-00 evidence

The full imported specification remains unchanged (SHA-256 EA4BAFC052AD19870862307E4A9A762B7393CF35A79B4DDE65F63AA67752758C). WP-00 established the four projects, strict Angular shell, loopback health endpoint, config/mode contracts, safe errors, lockfiles, CI, and documentation. Restore, client lint/format, source inspection, and Gitleaks passed in the earlier handoff. Historical no-build .NET discovery executed zero tests and is not acceptance evidence. The owner later accepted WP-00 explicitly; no builds or runtime checks are retroactively claimed.
