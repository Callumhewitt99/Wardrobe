# Implementation status

Last updated: 2026-12-27
Target release: P0

| Package | Status | Owner/branch | Evidence / blocker |
|---|---|---|---|
| WP-00 | In progress — scaffold committed; acceptance pending | wp-00-foundation | Baseline b71f34f committed. Configuration/error-contract follow-up saved. Builds, generated OpenAPI, and runtime/proxy/browser checks remain unverified; tests excluded at the owner's request. |
| WP-01 | Not started — dependency blocked | — | WP-00 must be accepted and merged first. |
| WP-02 | Not started | — | Depends on WP-01. |
| WP-03 | Not started | — | Depends on WP-02. |
| WP-04 | Not started | — | Depends on WP-02 and WP-03 contracts. |
| WP-05 | Not started | — | Depends on WP-01, WP-02, WP-03. |
| WP-06 | Not started | — | Depends on WP-04 and WP-05. |
| WP-07 | Not started | — | Depends on WP-05. |
| WP-08 | Not started | — | Depends on WP-04 and WP-07. |
| WP-09 | Not started | — | Depends on WP-01 through WP-08. |
| WP-10 | Not started | — | Requires accepted P0 release. |
| WP-11 | Not started | — | Requires accepted P0 release and separate approval. |

## Last handoff

- Package and requirement IDs: WP-00; foundations for WR-08 and network-free provider configuration. No WR requirement or T01–T22 acceptance case is claimed delivered.
- Repository inspection: initial repository had README.md plus untracked local Visual Studio state; no application, test suite, or implementation status. Existing IDE files were preserved and ignored.
- Specification: read in full and copied unchanged to root WARDROBE_BUILD_SPEC.md. Source and copy SHA-256: EA4BAFC052AD19870862307E4A9A762B7393CF35A79B4DDE65F63AA67752758C.
- Summary: four-layer .NET solution, strict standalone Angular shell, controller health endpoint, safe ProblemDetails, baseline DTO conventions, explicit environment mapping, local/fake mode selection, empty cookie/anti-forgery shells, original accessible UI, initial CI, and public-repository hygiene.
- Files changed: root specification/instructions/config/toolchain/solution/README/security files; four src/Wardrobe.* project trees and NuGet locks; src/wardrobe-web and npm lock; .github/workflows/ci.yml; docs/decisions, docs/api, deployment/manual-check docs; reserved tests/tools paths. Generated caches/tools are ignored.
- Schema/API changes: no database/schema/migration work. GET /api/v1/health returns only status=ok and no-store; development OpenAPI discovery configured. API JSON is camelCase; typed enum inputs reject numeric values; shared pagination/version envelopes established. Auth endpoints and domain resources are absent.
- Provider mode: deployed defaults disabled/disabled/manual; explicit development/testing fake mode selection only. No provider operations, external adapters, model IDs, credentials, personal fixtures, or data transmission.
- Environment inspected: Windows x64; installed SDK 10.0.405 selected instead of the machine's newer default; Node 24.24.0, npm 11.21.3. No personal host paths are recorded in tracked docs.
- Manual verification: source and config reviewed. No application startup, screenshot, viewport, keyboard, iPhone, HTTPS, or runtime acceptance checks performed.
- Decisions: [ADR 0001](decisions/0001-wp00-stack-and-boundaries.md), [ADR 0002](decisions/0002-owner-verification-constraints.md), [ADR 0003](decisions/0003-local-safety-and-public-source.md), [ADR 0004](decisions/0004-wp00-configuration-and-errors.md).
- Next eligible package: **WP-00 remains the active package. WP-01 is not eligible until acceptance gaps are resolved and WP-00 is accepted/merged.**

## Commands and actual results

| Command / check | Actual result |
|---|---|
| dotnet --info; node --version; npm --version | Toolchain available; selected versions pinned in README/global.json/Node files. |
| Public npm/NuGet metadata, official lifecycle/compatibility/OpenAPI/proxy docs | Exact releases and supported compatibility verified before selecting dependencies. |
| dotnet restore Wardrobe.sln --configfile NuGet.Config --packages .nuget/packages --disable-parallel | Exit 0; all four projects restored and NuGet lockfiles produced. |
| dotnet restore Wardrobe.sln --configfile NuGet.Config --packages .nuget/packages --locked-mode | Exit 0; all four projects restored with locks unchanged. |
| npm install --package-lock-only --ignore-scripts --no-audit --no-fund --cache .npm-cache | Exit 0; exact dependency lock generated. |
| npm ci --ignore-scripts --no-audit --no-fund --cache .npm-cache --fetch-retries=2 --fetch-timeout=30000 | Exit 0; 347 packages installed. No lifecycle/build scripts run. Transitive dts-resolver deprecation warning recorded below. |
| npm run lint (in src/wardrobe-web) | Exit 0; all files pass linting. |
| npm run format:check (in src/wardrobe-web) | Initial exit 1 for six formatting differences. npm run format corrected them; subsequent exit 0, all matched files use Prettier code style. |
| dotnet test Wardrobe.sln --no-build --no-restore | Exit 0, no output, **zero tests executed** because there are no test projects. Not acceptance evidence. |
| Gitleaks 8.30.0 dir . --redact --no-banner | Exit 0; no leaks found in working files at scan time. Scanner downloaded from official release and SHA-256 verified. |
| npm audit --omit=dev --audit-level=high | Exit 0; found 0 vulnerabilities in production dependencies. Does not audit all development tooling. |
| Source/copy SHA-256 comparison | Exact match; imported specification unchanged. |
| git diff --check | Exit 0; final static review additionally covered new, untracked source/docs files. |
| Final static source/config review | 72 source/docs files (excluding unchanged imported spec), 15 JSON files parsed, six XML project/config files parsed, all four project dependency directions matched, no personal host paths/names or non-Markdown trailing whitespace. NuGet lockfiles retain native generated formatting. |
| CI YAML | Source reviewed; workflow not executed. Optional parser checks were unavailable because Python and YAML parser packages are not installed; no parser result is claimed. |
| dotnet build / npm run build / ng serve / application startup | Not run, per owner instruction. |
| Angular test:ci / Playwright / xUnit suites | Not available; no existing suites and no new test scripts added. |
| GitHub Actions | Workflow saved; no run triggered or result claimed. |

Restricted sandbox attempts at public npm metadata/installation and NuGet restore initially failed with EACCES/unauthorized user NuGet configuration access. Public dependency operations were retried with scoped elevated execution and the repository NuGet configuration. One npm install failed with ECONNRESET before the lockfile/install retry succeeded. These environment failures are resolved for restore/install; they are not test failures. No automatic approval rejection occurred.

## Acceptance gaps and unblock steps

1. **Owner build:** run the two build commands in README, fix/report actual failures, review/commit the generated docs/api/wardrobe-v1.json. Builds and generated contract cannot be claimed verified until then.
2. **Automated coverage:** excluded from this continuation at the owner's explicit request ("no tests" / "Keep new tests deferred"). No tests are added or run. The specification's original test-based criteria remain unverified; empty directories are not suites.
3. **Runtime and browser acceptance:** after building, run the documented local startup commands and complete docs/manual-test-checklist.md (same-origin proxy, health/error/retry, 375/768/1440 widths, keyboard/focus/status, configuration failure modes). Starting either app in this session would require compilation.
4. **CI:** owner publishes/pushes or runs the workflow, then records actual run results. Build/format/lint/secret-scan success alone does not close the missing test/browser acceptance.
5. **Known scope limits:** Core is an empty domain boundary; no owner/auth endpoints, database, file store, provider adapter, thumbnail, wardrobe/outfit/trip feature, backup, or restore. Fake selection is only configuration. No real-provider, phone, performance, or production-hosting claims.
6. **Dependency warning:** dts-resolver 3.0.0 is deprecated upstream. It is transitive development tooling; no runtime capability is affected by that warning. Review during dependency maintenance instead of silently overriding transitive ranges.

Do not proceed to WP-01 until these WP-00 acceptance gaps are resolved and the owner accepts the package.

## Committed scaffold and continuation

- Saved the initial 73-file scaffold as b71f34f, chore(WP-00): scaffold local wardrobe foundation. The full specification was compared with the staged blob to confirm byte-for-byte preservation; its original Markdown hard-break spaces were intentionally retained.
- Current local branch: wp-00-foundation. The owner requested branch names without codex; the local branch was renamed and the preference recorded in AGENTS.md. No push, publication, main-branch merge, or CI run was performed.
- Continued WP-00 with listener validation that rejects ignored URL components, empty entries, repeated ports, and zero ports; DATA_ROOT checks now include a custom web root using platform-appropriate path comparisons.
- Unified status-only and exception ProblemDetails writing, added no-store error headers and a method_not_allowed code, and guarded the client's health response shape at runtime.
- Updated CI summaries and documentation to reflect the owner's explicit exclusion of tests. No tests or builds were run during this continuation.
- Verification: client lint and Prettier checks passed. The installed ASP.NET Core 10.0.16 reference documentation confirms the explicit JSON-response writer and Kestrel configuration overloads used. This is source-level evidence, not compilation or runtime verification.
- Follow-up source review: 74 source/docs files reviewed; 15 JSON and six project/config XML files parsed; no personal host paths/names or non-Markdown trailing whitespace found. The imported spec's SHA-256 is unchanged. Gitleaks working-directory scan and git diff --check both passed.
- No downstream work package was started. The owner's build, generated OpenAPI, and manual runtime/browser acceptance remain the next handoff actions.
