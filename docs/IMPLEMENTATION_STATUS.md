# Implementation status

Last updated: 2026-12-28
Target release: P0
Active branch: wp-03-clothing-review, based on accepted WP-02 commit abb65c5

| Package | Status | Owner/branch | Evidence / blocker |
|---|---|---|---|
| WP-00 | Accepted by owner | wp-00-foundation | Commits b71f34f and 0ec6ed3; no unrun check is represented as passing. |
| WP-01 | Accepted and committed | wp-01-owner-auth | Owner accepted; commit 1234f97. Builds/tests/runtime were not run. |
| WP-02 | Accepted and committed | wp-02-wardrobe-upload | Owner accepted; commit abb65c5. Earlier schema/native/background-removal limitations remain documented; unrun checks are not represented as passing. |
| WP-03 | Accepted by owner | wp-03-clothing-review | Owner explicitly accepted and authorized committing WP-03 and starting WP-04. Builds/tests/live smoke/schema integration remain deferred; acceptance does not imply unrun checks passed. |
| WP-04 | Authorized — not started | — | Start on a new branch after committing accepted WP-03. |
| WP-05 | Not started | — | Depends on WP-01, WP-02, WP-03. |
| WP-06 | Not started | — | Depends on WP-04 and WP-05. |
| WP-07 | Not started | — | Depends on WP-05. |
| WP-08 | Not started | — | Depends on WP-04 and WP-07. |
| WP-09 | Not started | — | Depends on WP-01 through WP-08. |
| WP-10 | Not started | — | Requires accepted P0 release. |
| WP-11 | Not started | — | Requires accepted P0 release and separate approval. |

## WP-03 handoff

- Authorization: owner accepted WP-02, requested its commit and a new WP-03 branch, and explicitly excluded builds/tests. Migrations remain excluded. Committed WP-02 as abb65c5 and created wp-03-clothing-review. No merge, push, publication, deployment, cloud enablement, or paid integration occurred. The owner has now accepted WP-03 and authorized its commit and a new WP-04 branch.
- Scope: WP-03 / WR-03, with T04/T06/T19/T20 source groundwork only. No test/runtime success is claimed. WP-04 has not started; Angular remains the preview shell.
- Contracts: Application owns the embedded strict version-1 JSON schema, typed fields/uncertainty/status/review contracts, and provider options. Independent bounded parsing rejects missing/extra/duplicate fields, unknown/numeric enums, malformed collections, excessive text/JSON, and normalizes supported values. No numeric confidence is claimed.
- Modes: disabled is the default and leaves manual metadata available; deterministic Fake clearly labels every field uncertain and supports valid/invalid/timeout/unavailable development scenarios. Disabled/fake do not resolve a network-capable adapter. No fake scenario was invoked by this session.
- Real adapter: framework HttpClient to the fixed OpenAI Responses endpoint, no redirects/cookies/tools/image URLs, strict text.format schema, store:false. Requires real mode, private key, owner-selected compatible model, and explicit WARDROBE_ALLOW_CLOUD_PHOTOS=true. No model/key/consent is configured. Status means configuration readiness, not verified provider/model health. Browser consent/settings remains WP-09.
- Privacy/resources: only a newly sanitized PNG from the Original, max 1024-pixel edge/5 MiB, plus static instructions/schema. No filename/path/owner ID/wardrobe notes are sent. Request/response/output bounds are 8 MiB/256 KiB/2048 tokens, with a thirty-second provider deadline within the existing cooperative worker budget. store:false is not a zero-retention promise; disclosure links current provider policy.
- Durability/quota: reuses fenced Tagging jobs, bounded three-attempt transient retry and Retry-After handling, separate proposal generation uniqueness. A fenced write transaction reserves metadata-only ProviderCalls before each external invocation and checks rolling hourly quota (default twenty per owner). Failed/unknown reservations count conservatively; fake is excluded. Cleanup retains audit metadata thirty days. No raw provider envelope, prompt/photo, key, or personal error message is logged/stored in usage.
- Review: detail/list exposes latest twenty typed proposals with provenance/uncertainty/review/base-version/stale/fake flags. Explicit approve/correct/discard requires owner session, CSRF, expectedVersion and, for approval, matching base version. Proposal values never auto-fill garment metadata. Meaningful certain fields apply before explicit owner corrections; null/Unknown/uncertain values preserve known data and existing notes. Manual save remains authoritative; late completion cannot downgrade Ready or overwrite owner fields.
- Source changes: Core suggestion state/audit entity; Application schema/contracts; Infrastructure adapters/image preparation/tagging executor/review/catalog/uploads/job/schema mappings; Api configuration/composition/status/review routes/safe errors; configuration and handoff/security/schema/ADR docs. No new dependency, tests, fixtures, migration, or upgrade script.
- Documentation: [recognition/review](recognition-and-review.md), [API](api/README.md), [schema](schema.md), [ADR 0007](decisions/0007-wp03-recognition-and-owner-review.md).

## Actual verification for WP-03

| Command / action | Actual result |
|---|---|
| Accepted source review, git commit / git switch | WP-02 secret/whitespace checks passed before commit; saved as abb65c5 and started wp-03-clothing-review from a clean tree. |
| Official OpenAI documentation review | Image-input, structured-output, quickstart, and data-control documentation consulted; no live model selected or compatibility claim made. |
| Source inspection | Inward project boundaries, provider selection/consent, sanitized-image path, request bounds, strict validation, fences/quota, stale-review behavior, and safe logs reviewed. Source evidence only, not compilation. |
| Source/config integrity | 127 source/docs files inspected excluding the unchanged imported spec; sixteen JSON and six project/config XML files parsed; four inward project-reference directions preserved. Literal personal-host path/name and non-Markdown trailing-whitespace inspection passed. |
| git diff --check | Passed after source/docs edits. |
| Gitleaks 8.30.0 dir . --redact --no-banner | Exit 0; no leaks found in current working files. |
| Builds / tests / application / image/provider calls / owner commands | Not run or added. No initialized/reset/upgraded database, fixture, paid request, or cloud-photo enablement. |
| Generated OpenAPI / live model / runtime acceptance / CI | Not generated, executed, or triggered; no passing result claimed. |

No dependencies changed, so no additional restore was needed for WP-03. These source checks do not establish compilation, SQLite behavior, fake/disabled runtime behavior, provider compatibility, or concurrency correctness. No verification script or test suite was added. The imported specification remains unchanged.

## WP-03 integration gates before the next package

1. **Owner build/runtime:** compilation, current generated OpenAPI, fake/schema/error/quota/review flows, SQLite transactions/recovery, and authenticated API behavior remain unverified under the explicit no-build/no-test instruction.
2. **Existing-schema integration:** suggestion JobId/GenerationId/BaseItemVersion/ReviewStatus and ProviderCalls require an owner-managed, data-preserving schema update, in addition to prior WP-02 changes. Migrations/upgrades are excluded; EnsureCreated cannot upgrade an existing database. Do not discard data to bypass this gate.
3. **Real integration:** no model selected, credentials installed, consent enabled, photo sent, or live call made. The owner must verify current model image/strict-schema support and separately authorize a bounded smoke check with a synthetic or explicitly approved image. Fake output is not evidence of live capability.
4. **Consent/UI:** host-owner opt-in/disclosure is implemented through configuration. Browser consent/settings remains WP-09 and wardrobe review UI remains WP-04. No public hosting is authorized.
5. **Carried release gaps:** WP-02 native/image quality and true background removal remain unverified/unavailable; WR-04 is still incomplete. Original specification test-based acceptance is not claimed met. The owner has explicitly accepted WP-03 and authorized WP-04 despite these recorded verification exclusions.

## Accepted WP-02 handoff (historical package scope)

- Authorization: owner accepted WP-01, requested its commit and a new WP-02 branch, and explicitly excluded builds/tests. The migration exclusion remains active. Saved WP-01 as 1234f97 and created wp-02-wardrobe-upload. No merge, push, publication, deployment, or paid integration occurred.
- Scope/requirements: WP-02; WR-01/WR-02/WR-08 groundwork and degraded WR-04 path. Source groundwork for T02–T05, T07, T16, T22 only; no test/runtime pass is claimed.
- Catalog: owner-filtered list/search/filter pagination, stable sort, original fallback image URLs, detail/images/jobs, presence-aware typed metadata patch, explicit manual approval, soft archive/restore, and expectedVersion conflicts.
- Uploads: one image per multipart request; bounded bytes/signatures/codec/pixels/edge/frame/depth; sanitized full-size PNG; original/jobs/record commit under a fenced idempotency reservation. Raw filenames/MIME do not control paths/decoding.
- Privacy/resources: bounded multipart RAM buffering (not raw system-temp spill), private staging, raw-input deletion, one shared native decoder gate, two concurrent upload requests, opaque private keys, owner-authorized streams, no-store/nosniff, no cloud/photo/provider calls.
- Local codec: SkiaSharp 4.159.0 plus matching headless Linux native assets, exact package locks. Oriented 8-bit sRGB bitmap to lossless PNG without source metadata chunks; thumbnail max long edge 480 without upscaling. Default 15 MiB file / 25 MP / 16,384 edge limits. 16-bit PNG, animation, HEIC/HEIF, corrupt and excessive input are rejected with guidance.
- Idempotency: UploadAttempts owner/key/hash/result, unique index, recoverable ten-minute reservation/fencing, 24-hour retention. Identical completed retry returns the same current item; changed bytes/name conflict; in-flight duplicate conflicts with Retry-After. No second garment/current job created.
- Jobs: unique current item/operation, atomic claim/attempt count, five-minute lease token, bounded transient retries, fenced transactional derivative replacement, expired-lease recovery/exhaustion, explicit failed/cancelled retry, shutdown recovery. Worker does not write garment metadata.
- Cleanup: private generated staging after a one-hour grace and old unreferenced PNG objects after twenty-four hours; up to 100 each per ten-minute pass. Failed reference checks keep files. Expired idempotency records are removed without deleting garments.
- Background removal: unavailable in both disabled/fake modes, with explicit failed/unavailable job result, preserved Original, and no Processed image. No crop/resize is represented as background removal. WR-04 remains incomplete. Tagging stays unavailable until WP-03; manual metadata remains usable.
- Schema: UploadAttempts entity/table, ProcessingJobs.LeaseToken/status concurrency, unique item/operation index, same-owner item result FK. No migration/alter/upgrade was generated or executed. Existing WP-01 databases are not automatically compatible.
- Changed areas: Core upload/job records; Application wardrobe/image contracts; Infrastructure catalog/metadata/upload, local assets/decoder, job runner/cleanup and mappings; Api DTO/controllers/worker/composition/form limits/errors; locks, ignore rules, API/schema/setup/security/decision docs.
- Documentation: [uploads/jobs](uploads-and-jobs.md), [API](api/README.md), [schema](schema.md), [ADR 0006](decisions/0006-wp02-private-media-and-jobs.md).
- Owner acceptance: WP-02 explicitly accepted, with instructions to commit and start WP-03 on a new branch, without builds or tests. Acceptance does not imply that unrun checks passed.

## Actual verification for accepted WP-02

| Command / action | Actual result |
|---|---|
| Starting tree / instructions / spec / status review | Accepted WP-01 working changes inspected; source secret scan and whitespace checks passed before commit. |
| git commit / git switch | WP-01 committed as 1234f97; new wp-02-wardrobe-upload branch created with a clean starting tree. |
| Public NuGet and official API/license review | Verified SkiaSharp and headless Linux native package 4.159.0; NuGet metadata identifies MIT license. Official codec/resizing docs and installed XML references consulted. |
| dotnet restore Wardrobe.sln --configfile NuGet.Config --packages .nuget/packages --disable-parallel | Exit 0; all four projects restored; image-library locks updated. |
| dotnet restore Wardrobe.sln --configfile NuGet.Config --packages .nuget/packages --locked-mode | Exit 0; all four projects restored with updated locks. No build/test command executed. |
| Installed reference inspection | Confirmed codec creation/pixel/encoding/resize/matrix, authorized stream response, and parameterized FromSqlInterpolated APIs. Source evidence only, not compilation. |
| git diff --check | Passed after source edits; NuGet lock line-ending notices are informational. |
| Builds / tests / migrations / application startup / owner commands | Not run or added. No database/owner was initialized, reset, upgraded, or seeded; no image was actually processed by this session. |
| Generated OpenAPI / runtime/native quality / recovery / OS permissions | Not executed; owner verification pending. |
| GitHub Actions | Not triggered; no result claimed. |
| Final source/config inspection | 115 source/docs files inspected (excluding unchanged imported spec), 15 JSON and six project/config XML files parsed, four inward project-reference directions preserved; no personal host paths/names or non-Markdown trailing whitespace found. |
| Gitleaks 8.30.0 dir . --redact --no-banner | Exit 0; no leaks found in current working files. |

These dependency/source checks do not establish compilation, SQLite behavior, native codec correctness, recovery, or runtime security. The imported spec's SHA-256 is unchanged. No verification script or test suite was added.

## Carried WP-02 limitations

1. **Existing-schema integration:** WP-01 databases need a data-preserving update for UploadAttempts, the job lease token, and current-operation uniqueness. Migrations/upgrade execution are excluded. EnsureCreated does not upgrade an existing schema. Do not delete or reset user data to bypass this gate.
2. **Owner build/contract:** compilation and the current generated docs/api/wardrobe-v1.json remain unverified under the no-build instruction. Use the README handoff commands and review the actual result.
3. **Native/image quality:** no JPEG/PNG/WebP/photo fixtures, EXIF/colour checks, native-load checks, uploads, memory/performance measurements, browser/device flows, or crash/restart scenarios were run. The 8-bit working format rejects 16-bit PNG; unusual JPEG/HDR precision is not claimed verified.
4. **Background removal:** no true adapter/quality verification. The unavailable/fake path is honest degraded operation, not WR-04 delivery. Do not close the release's background-removal gate based on thumbnails.
5. **Native cancellation:** the sixty-second budget is cooperative and cannot forcibly interrupt a native codec call. Single-operation/resource limits and lease fencing mitigate impact; no hard wall-clock guarantee is made.
6. **Excluded verification:** no test scripts, fixtures, integration harness, or migrations added. Original test-based acceptance is not claimed satisfied.
7. **UI and later features:** the client remains a preview shell with an HTTP health proxy, not a working wardrobe upload/login UI. WP-03 now supplies recognition/review source; stylist, trips, backup/restore, mobile HTTPS, and public hosting remain later work.

## Accepted package history

The imported build specification remains byte-for-byte unchanged (SHA-256 EA4BAFC052AD19870862307E4A9A762B7393CF35A79B4DDE65F63AA67752758C). WP-00 established the scaffold/contracts/config/CI and was accepted at 0ec6ed3. WP-01 established the owner/schema/authentication/private-path foundation and was accepted/committed as 1234f97. WP-02 established private upload/catalog/image jobs and was accepted/committed as abb65c5. Earlier restore/client lint/format/source/secret checks are historical; no build/runtime success is retroactively claimed. Historical no-build discovery executed zero tests and is not a passing suite.
