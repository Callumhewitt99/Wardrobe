# Implementation status

Last updated: 2026-12-29
Target release: P0 release verification
Active branch: release-verification-coverage, based on accepted release verification commit 12e1233

| Package | Status | Owner/branch | Evidence / blocker |
|---|---|---|---|
| WP-00 | Accepted by owner | wp-00-foundation | Commits b71f34f and 0ec6ed3; no unrun check is represented as passing. |
| WP-01 | Accepted and committed | wp-01-owner-auth | Owner accepted; commit 1234f97. Builds/tests/runtime were not run. |
| WP-02 | Accepted and committed | wp-02-wardrobe-upload | Owner accepted; commit abb65c5. Earlier schema/native/background-removal limitations remain documented; unrun checks are not represented as passing. |
| WP-03 | Accepted and committed | wp-03-clothing-review | Owner accepted; commit 265c6fe. Builds/tests/live smoke/schema integration remain deferred; acceptance does not imply unrun checks passed. |
| WP-04 | Accepted and committed | wp-04-wardrobe-frontend | Owner accepted the browser wardrobe. Commit 810d935. Build and device verification remain deferred. |
| WP-05 | Accepted and committed | wp-05-stylist-engine | Commit c08fcae. Runtime verification remains deferred. |
| WP-06 | Accepted and committed | wp-06-stylist-frontend | Commit 1fa74ec. Build and browser verification remain deferred. |
| WP-07 | Accepted and committed | wp-07-trip-planner | Commit 667bee7. Runtime verification remains deferred. |
| WP-08 | Accepted and committed | wp-08-trip-frontend | Owner accepted the trip and packing screens. Commit a69b20a. |
| WP-09 | Accepted and committed | wp-09-local-release | Commit 7adbeb4. Deferred release checks remain recorded below. |
| WP-10 | Accepted and committed | wp-10-wardrobe-enhancements | Commit 6e611e2. The P1 schema requirement and deferred checks remain recorded below. |
| WP-11 | Installation slice accepted and committed | wp-11-installable-web-app | Commit 87b0504. Device verification remains deferred. |
| WR-04 | Accepted and committed | wr-04-background-removal | Commit 7c55201. Target-host derivative quality remains unverified. |
| Release verification | First slice accepted and committed | release-verification-suite | Commit 12e1233 adds integration, browser and performance fixture source. |
| Release verification coverage | Implemented in source, awaiting owner review | release-verification-coverage | Recovery and failure cases, three Chromium viewport sizes, and opt-in WR-04 regression coverage. Owner runs the suites and performance fixture. |

## Release verification handoff

- Committed the accepted first slice as 12e1233 and created release-verification-coverage from that commit. Build and test execution remain deferred.
- Added a shared fixture for real loopback HTTPS, synthetic accounts, and disposable SQLite and image storage. Integration cases exercise owner and CSRF boundaries, uploads and derivatives, leases, version conflicts, outfit and trip constraints, backup/restore and immutable wear records.
- Added Chromium scenarios at desktop and narrow widths and a fixture that measures a 300-garment catalogue, an approximately 5 MiB JPEG upload, outfit generation and a fourteen-day trip. The manual workflow and local commands use locked dependencies. [Coverage and commands](release-verification-suite.md) · [ADR 0017](decisions/0017-release-verification-fixtures.md)
- Added active worker crash recovery, owner edits during tagging, rollback during a trip-plan write, and corrupt restore rejection. Added weather failure and partial coverage, private owner-scope assertions, and an HTTP request size case. Chromium now covers upload recovery, concurrent changes across tabs, and tablet width. [ADR 0018](decisions/0018-release-verification-failure-coverage.md)
- The local background-removal test checks output pixels using the owner’s installed model. The default suite covers missing configuration and manual review. Target Windows and iPhone validation, accessibility walkthroughs, visual WR-04 quality, and performance results remain open. [Opt-in setup](release-verification-suite.md#opt-in-local-background-removal) · [Release blockers](release-readiness.md#release-blockers)

## Source checks for the coverage continuation

| Check | Result |
|---|---|
| Syntax and formatting | Parsed 13 C# and four TypeScript source files. Relative TypeScript imports and Prettier checks passed. |
| Repository hygiene | Whitespace and redacted Gitleaks checks passed. The imported specification hash is unchanged. |
| Builds and execution | Deferred by the owner. Suites, the performance fixture, the local model and the workflow were not run. |

## Source checks for the release verification slice

| Check | Result |
|---|---|
| Dependency lockfiles | NuGet restore generated the two new project locks. Metadata-only npm resolution generated the Playwright lock. |
| Source and configuration | Parsed eight C# files, two project files, and seven TypeScript and JSON files. Prettier checks passed for the browser suite and manual workflow. The imported specification hash is unchanged. |
| Whitespace and secrets | git diff --check and the redacted Gitleaks scan passed. |
| Builds, suites and benchmark | Deferred. No browsers were installed and the workflow was not dispatched. |

## WR-04 handoff

- Committed the accepted WP-11 installation slice as 87b0504 and created wr-04-background-removal. The owner accepted WR-04 and requested its commit and the remaining release blockers.
- Added optional CPU U²-Net-p segmentation with pinned Python dependencies and a verified-at-load model digest. The process takes a fixed RGB frame and returns a bounded alpha mask. No raw upload, private garment path or inherited provider key reaches the worker. Native decoding and PNG encoding stay in the shared pipeline.
- Configured local mode queues new jobs and supports retry for previously unavailable jobs. A successful job writes an authorized transparent Processed image while preserving the sanitized Original and Thumbnail. Disabled, fake, missing-runtime and ineffective-mask outcomes keep manual review available. No database change was required for WR-04. [Owner setup and verification](background-removal.md) · [ADR 0016](decisions/0016-wr04-local-background-removal.md)
- The owner excluded builds and tests. The release record still needs evidence of genuine transparent derivatives and successful fallback on the target host. [Release blockers](release-readiness.md#release-blockers)

## WR-04 verification

| Check | Result |
|---|---|
| Accepted WP-11 Git and secret hygiene | The staged whitespace check and redacted scan passed before commit 87b0504. The new branch started clean. |
| Source integrity | Parsed 94 C# syntax trees, 6 XML files, 18 JSON files, 43 TypeScript files and the Python worker source. Checked browser imports and templates. The imported specification hash remains unchanged. |
| Lint, formatting, whitespace and redacted secret scan | Passed. No leaks reported. |
| Builds, tests, model inference and derivative quality | Deferred. |

## Accepted WP-11 handoff

- The owner accepted WP-10, committed as 6e611e2. The owner accepted the WP-11 installation slice and authorized a separate branch for WR-04 background removal.
- Started P2 with browser installation under WR-11. Added an origin-relative manifest, Threadkeep icons, explicit HTTPS serving of those public assets, and on-device guidance under More. Browser-managed installation retains the existing host connection and sign-in. [Installation guide](install-web-app.md) · [ADR 0015](decisions/0015-wp11-installable-web-app.md)
- This slice uses the installed browser window without adding a service worker or offline wardrobe storage. The owner excluded builds and tests. Host startup, real installation and stand-alone launch on Windows and iPhone remain pending.

## WP-11 verification

| Check | Result |
|---|---|
| Accepted WP-10 Git and secret hygiene | Staged whitespace check and redacted secret scan passed before commit 6e611e2. The new branch started clean. |
| Installation assets | Verified manifest identity and scope, eligible icon sizes, PNG headers, the maskable icon safe area, Angular asset configuration, and exact host paths and MIME declarations. |
| Source integrity | Parsed 93 C# syntax trees, 6 XML files, 18 JSON files, the web manifest and 43 TypeScript files. Resolved relative browser imports and template paths. The imported specification hash remains unchanged. |
| Lint, formatting, whitespace, and secrets | Passed. The redacted scan found no leaks. |
| Builds, tests, deployment, app startup, and actual browser installation | Deferred. |

## Accepted WP-10 handoff

- The owner accepted WP-09, committed as 7adbeb4. The owner accepted WP-10 and requested its commit and a new WP-11 branch.
- Added versioned garment favourites and a favourites filter. Available and Laundry views support batch state changes, with owner and version checks and all-or-nothing updates.
- Wear statistics count immutable wear-event garment snapshots. Cost per wear uses per-garment minor units and currency, rounds half up, and stays unavailable until a price and logged wear exist.
- Trip weather supports separate host opt-in, a deterministic development mode, location choices, bounded caching and refresh, coverage and attribution. Only an explicit lookup can make external weather requests. Generation can use a selected fresh matching forecast for days without manual weather.
- The P1 model adds an IsFavourite column defaulting false. Existing WP-09 data and backups need a schema-compatible release or separately handled compatibility work. The owner excluded builds, tests and migrations. Live weather, T15, full browser flows, and database behavior await verification. [Usage and compatibility](wardrobe-enhancements.md) · [ADR 0014](decisions/0014-wp10-wardrobe-and-weather.md)

## WP-10 verification

| Check | Result |
|---|---|
| Accepted WP-09 Git and secret hygiene | Staged whitespace and redacted Gitleaks scan passed before commit 7adbeb4. The new branch started clean. |
| Source integrity | Parsed 93 C# syntax trees, 6 XML files, 18 JSON files and 43 TypeScript files. Resolved relative browser imports and resource paths. The specification SHA-256 remains unchanged. |
| Angular lint, Prettier, whitespace, and secret scan | Passed. The redacted Gitleaks scan reported no leaks. |
| Builds, tests, schema upgrades, SQLite operations, app startup, browser flows, CI, and live provider calls | Deferred. |

## Accepted WP-09 handoff

- Committed accepted WP-08 as a69b20a and opened wp-09-local-release. The owner accepted WP-09 and requested its commit and a new WP-10 branch.
- Added offline backup and restore for SQLite and referenced images. Restores check the manifest, hashes, references and exact schema, use a new private directory, and require a local password reset before startup. Backups clear sessions and password verifiers from the copy and omit key rings and raw staging. The operation lock coordinates current app and owner commands. [Recovery guide](backup-and-restore.md)
- Added optional same-origin HTTPS serving for the built browser. Kestrel stays on loopback. The owner guide covers protected Windows startup and an optional private HTTPS proxy with phone certificate trust. [Windows and iPhone guide](windows-and-phone.md)
- Added authenticated Settings under More. Owner profile changes use CSRF and version checks. Provider consent remains in protected host configuration. The browser shows loaded flags, effective modes and sharing disclosures. [Settings API](api/README.md#wp-09-settings) · [ADR 0013](decisions/0013-wp09-local-release.md)
- Added advisory reporting to CI and documented the synthetic 300-garment workload. The owner excluded builds, tests and test scripts. The automated suite, runnable performance fixture, target PC and iPhone results, and full recovery rehearsal remain outstanding. WR-04 still requires a real background-removal derivative. Existing schema compatibility remains a separate gate. [Release blockers](release-readiness.md#release-blockers)

## WP-09 verification

| Check | Result |
|---|---|
| Accepted WP-08 Git and secret hygiene | Whitespace and redacted secret scan passed before a69b20a. The new branch started clean. |
| Advisory audits | npm reported zero known advisories. NuGet listed no vulnerable packages across four restored projects, including transitives. |
| Angular lint and Prettier | Both passed. |
| Source integrity and whitespace | Parsed 86 C# syntax trees, 6 XML files, 18 JSON files and 40 TypeScript files. Resolved relative browser imports and resource paths. The specification SHA-256 remains unchanged. git diff --check passed. |
| Redacted Gitleaks scan | Exit 0. No leaks found. |
| Builds, tests, application and backup/recovery execution, migration, cloud calls, Windows hosting and iPhone verification | Deferred. CI was not triggered. |

## Accepted WP-08 handoff

- WP-07 was accepted and committed as 667bee7. The owner accepted WP-08 and requested its commit and a new WP-09 branch.
- Authenticated /trips, /trips/new and /trips/:id use the existing trip API. The responsive navigation enables Trips on desktop and mobile. Calendar fields stay in YYYY-MM-DD and render without a local time zone shift.
- Trip details cover dates and packing preferences. The day editor supports daytime and evening activities, dress codes and manual weather. A date change that removes planned outfits displays the server's affected dates and requires confirmation before resubmission.
- Generation shows progress and private outfit boards, with existing plans visible until save succeeds. Regeneration asks for confirmation. Stopping the wait, encountering a stale version or losing a write response prompts a reload before another write. Dirty inputs remain until a successful save or an explicit discard.
- Packing groups unique planned garments with use dates and editable manual extras. Checkbox and manual edits use the latest displayed trip version and update from the saved response. Regeneration and reload use the backend's retained manual entries and packed flags.
- The owner excluded builds and tests. Compilation, browser verification, the full itinerary generation and reload flow, responsive interaction and stale recovery remain unverified. The owner authorized WP-09. [Browser trips handoff](browser-trips.md)

## WP-08 verification

| Check | Result |
|---|---|
| Accepted WP-07 scan and Git | Whitespace and redacted secret scan passed before 667bee7. The new branch started clean. |
| Contract and source review | Reviewed route wiring, calendar-only dates, confirmations, mutation versions, unchanged drafts and checklist responses. |
| Angular lint and Prettier check | Both passed. |
| Source integrity and whitespace | Inspected 207 files, parsed 18 JSON files and 38 TypeScript sources, and resolved relative client imports and template/style paths. The imported specification SHA-256 remains unchanged. git diff --check passed. |
| Redacted Gitleaks scan | Exit 0. No leaks found. |
| Builds, tests, app startup, browser flows and provider calls | Deferred. |

## Accepted WP-07 handoff

- WP-06 was accepted and committed as 1fa74ec. The owner accepted WP-07 and requested its commit and a new WP-08 branch.
- The authenticated trips API creates inclusive DateOnly days, edits per-day activities, dress codes and manual conditions, and supports an optional evening outfit. Versioned metadata, day, generation and packing writes share the trip's version. Date edits keep overlaps and require confirmation before removing days with saved outfits.
- Local planning reuses stylist slot and ranking rules, covers every requested outfit, honors no-reuse and warns when a soft packing target is exceeded. A bounded option reuses the existing stylist provider for up to four calls under its existing quota and concurrency gate. Real trip assistance also needs separate host consent. No provider was enabled or invoked by this work.
- The whole plan validates before opening the write transaction. The transaction rechecks version and eligibility, then replaces outfits and reconciles one generated checklist row per garment. It preserves manual extras and retained packed states. The response derives each garment's use dates from saved outfit rows.
- WP-07 uses the existing trip schema and JSON fields. No migration or database upgrade was generated or executed. WP-08 now adds the browser screens. [Trip planner handoff](trip-planning.md)

## WP-07 verification

| Check | Result |
|---|---|
| Accepted WP-06 scan and Git | Whitespace and redacted secret scan passed before commit 1fa74ec. The new branch started clean. |
| Source review | Reviewed date coverage, owner scoping, version checks, bounded planning, eligibility revalidation, checklist reconciliation and transaction boundaries. |
| Source and configuration | Inspected 191 files and parsed 18 JSON and six XML files. Inward project references and the imported specification checksum match. git diff --check passed. |
| Redacted Gitleaks scan | Exit 0. No leaks found. |
| Builds, tests, startup, runtime data and provider calls | Deferred. Compilation, the three-day runtime path, DST behavior, stale concurrency and SQLite rollback remain unverified. |

## Accepted WP-06 handoff

- WP-05 was accepted and committed as c08fcae. The owner accepted WP-06 and requested its commit and a new WP-07 branch.
- Authenticated /stylist, /outfits and /outfits/:id use typed clients for the existing API. Today shows recent saved looks. The desktop sidebar and mobile navigation link to Stylist, with saved looks reachable from Today, Stylist and More.
- The brief accepts an occasion, dress code, count and optional manual weather. The lock picker queries ready, available garments by slot, with search and paging. Boards show private photos, slots, eligibility warnings, explanations and source attribution. Locks and exclusions carry into regeneration. An infeasible response explains missing garment categories.
- Generation can be cancelled. Prior options survive cancel or failure. Saving is explicit, uses the brief sent for that result, and rechecks eligibility through the server. No normal browser flow uses mock data.
- Saved looks include a paginated list, name and notes editing, versioned removal with confirmation, and recent wear. The form keeps edits after a conflict until the owner reloads. The wear form sends an outfit ID and calendar date and refreshes the history returned by the API.
- Application startup, browser and device verification, generated OpenAPI, runtime SQLite behavior and live cloud styling remain unverified. The owner authorized WP-07. [Browser stylist handoff](browser-stylist.md)

## WP-06 verification

| Check | Result |
|---|---|
| Accepted WP-05 scan and Git | Whitespace and redacted secret scan passed before c08fcae. The WP-06 branch started clean. |
| Angular lint and Prettier check | Both passed. |
| Source review | Compared the typed client with the accepted endpoints and reviewed session, request cancellation, generation context, saved versions and calendar date handling. |
| Source integrity and whitespace | Inspected 183 files and parsed 18 JSON files. The imported specification's SHA-256 remains unchanged. git diff --check passed. |
| Redacted Gitleaks scan | Exit 0. No leaks found. |
| Builds, tests, browser startup and provider calls | Deferred. |

## Accepted WP-05 handoff

- WP-04 was accepted and committed as 810d935. WP-05 started from that commit on wp-05-stylist-engine. The owner accepted WP-05 and requested its commit and a new WP-06 branch.
- WP-05 covers the backend of WR-05 and WR-06, including generation, locks and exclusions, owner-scoped save/list/edit/delete and wear-event history. WP-06 adds the browser flows. Trips remain later work.
- Application owns slot rules, ranking, provider contracts and strict schema validation. Infrastructure owns the eligible inventory query, current wardrobe hydration, durable quota and transaction boundaries. The deterministic fallback returns one complete option when feasible and reports missing categories when it cannot form one.
- Real styling uses the fixed OpenAI Responses adapter with the selected private model and separate text consent. It has a 30-second per-call deadline and a 65-second cooperative provider budget. Invalid proposals can trigger one correction. Provider failures use local fallback. The fake provider can simulate invalid IDs, duplicate slots, timeout and empty output. No provider was called or enabled.
- Outfit writes revalidate current eligibility and slot rules. Edits and deletes require the outfit version. Wear records snapshot the item IDs in the same transaction and preserve them when the outfit changes or is removed.
- The audit model uses optional ProviderCalls.JobId for text styling. Existing databases that require a JobId need a separate compatible schema before reserving cloud calls. Local generation and outfit persistence use the existing wardrobe, outfit and wear tables. Migrations and database upgrades were excluded.
- [Stylist and wear handoff](stylist-and-outfits.md), [API](api/README.md), [schema](schema.md) and [ADR 0009](decisions/0009-wp05-stylist-and-wear.md) describe the contract.

## WP-05 verification

| Check | Result |
|---|---|
| Accepted WP-04 source scan and Git | Whitespace and redacted secret scan passed before commit 810d935. The new branch started clean. |
| Official documentation and installed API references | Reviewed Responses structured output and Microsoft.Data.Sqlite transaction behavior, and checked the installed HttpClient handler and redaction declarations. |
| Source review | Reviewed candidate/lock invariants, schema checks, owner filters, slot and version validation, outfit/wear transaction boundaries, quota and consent. |
| Source/config integrity | Inspected 169 files, parsed 18 JSON and six project/config XML files, and checked inward project references. The imported specification's SHA-256 remains unchanged. git diff --check passed. |
| Redacted Gitleaks scan | Exit 0. No leaks found. |
| Builds, tests, startup, schema upgrades and live calls | Deferred by owner instruction or separate provider consent. API contract generation and live model support remain unverified. |

Owner verification still covers compilation and generated OpenAPI, SQLite availability races, immutable wear snapshots, rule-based/fake flows, and separately consented cloud compatibility. The owner authorized WP-06. The existing native image and browser verification items below remain open.

## Accepted WP-04 handoff (historical package scope)

- The owner accepted WP-03, requested its commit and a new branch, and excluded builds and tests. WP-04 began at 265c6fe on wp-04-wardrobe-frontend. The owner has now accepted WP-04 and authorized its commit and a new WP-05 branch.
- Scope: WP-04 / WR-01–WR-03 and wardrobe/auth portions of WR-08. T02/T03/T04/T06/T07/T16/T18/T20/T22 have frontend source groundwork. Runtime verification remains deferred.
- Client architecture: strict standalone OnPush components, lazy guarded routes, typed DTOs/controlled values and focused API/CSRF/session/queue boundaries; native semantic forms. No new dependency, fixture/test script, migration, backend use case, provider setting, or schema change.
- Authentication: HTTPS-only password submission, session restoration, safe errors and allowlisted return paths; explicit session-bound CSRF bootstrap/refresh and at most one pre-action csrf_invalid replay. Session revision fences late 401s and token responses. Cookie auth remains server-authoritative; no persistent client credential/token store.
- Catalog/Today: actual inventory/review counts and recent garments; URL-backed search/category/colour/season/formality/availability/review/archive filters and stable pagination, loading/empty/error/retry states. No fake wardrobe or unavailable outfit/trip content presented as complete.
- Uploads: native multi-picker/camera hint, one garment per image, one request at a time, twenty-entry/150 MiB retained-file limit, advisory JPEG/PNG/WebP and 15 MiB checks, native progress and per-file status/error/stop/retry. UUID key/photo/name freeze on first attempt; explicit retry reuses them, with a conservative twenty-three-hour cutoff. Success releases bytes; root-scoped queue survives SPA navigation but clears on session transitions/tab loss. No persistent browser queue or raw preview decoding. Lost/cancelled responses may have committed, so inspect/reconcile before reselecting photos.
- Detail/review: private Original/Thumbnail/Processed controls, Original/text fallback, real job status/attempt/retry, safe unavailable background removal, separate fake/uncertain/stale suggestions, explicit approve/correct/discard/manual save, archive/restore. Editor sends field differences and explicitly edited fields with expectedVersion; an edit back to baseline still overrides a proposal. Dirty baseline stays separate from polled detail. Conflicts preserve input; explicit successful reload resets it. Price parsing uses currency scale/integer arithmetic and rejects unsafe browser precision.
- Polling/lifecycle: lightweight jobs approximately every two seconds while visible, detail only on job change, terminal/error/navigation stop and explicit refresh resume. Reads cancel before commands; reused-route mutations cancel. No stale response deliberately repaints newer saved data/forms. These are source observations, not concurrency/runtime proof.
- UI: original paper/charcoal/green identity, local fonts and arched brand, one sidebar/mobile-bottom navigation, safe-area spacing, real imagery, focus/labels/native progress/disclosures/status/error announcements and reduced motion. Stylist/Trips remain unavailable; More contains links/privacy/scope information, not WP-09 settings.
- HTTPS handoff: npm start selects localhost:4200 HTTPS; verifying proxy targets HTTPS 7080, with private ignored certificate/key paths and owner-managed NODE_EXTRA_CA_CERTS. HTTP start:preview blocks passwords. Optional API https-fake profile keeps adapters deterministic. No certificates were generated/exported/trusted and no TLS verification disabled.
- Documentation: [browser wardrobe](browser-wardrobe.md), [API](api/README.md), [deployment](deployment.md), [ADR 0008](decisions/0008-wp04-browser-wardrobe.md), README/security/manual acceptance references.

## Actual verification for WP-04

| Command / action | Actual result |
|---|---|
| Accepted source / git commit / git switch | WP-03 whitespace and redacted secret scan passed before commit; saved as 265c6fe; new wp-04-wardrobe-frontend started clean. |
| Official documentation / installed declarations | Consulted Angular HTTP/XHR/interceptors/dev proxy, .NET certificates and Node trust docs; pinned installed declarations confirm withXhr/reportUploadProgress. No model/provider capability changes. |
| npm --prefix src/wardrobe-web run format | Exit 0; Prettier formatted the client source/config without compilation. |
| npm --prefix src/wardrobe-web run lint | Exit 0; all files passed Angular/TypeScript/template linting. This is not a build or strict-template type check. |
| npm --prefix src/wardrobe-web run format:check | Exit 0; all matched files use Prettier style. |
| Source/config integrity | 150 source/docs files inspected excluding the unchanged imported spec; seventeen JSON and six project/config XML files parsed. No literal personal host paths/names or non-Markdown trailing whitespace found. Backend project/dependency locks unchanged. |
| git diff --check / certificate ignores | Passed; .local-certs/localhost.pem and localhost.key are ignored. No actual certificate files were created. |
| Gitleaks 8.30.0 dir . --redact --no-banner | Exit 0; no leaks found in current working files. |
| Builds / tests / app/browser / certificates / data/provider commands | Not run or added. No fixture, database/owner/schema update, certificate export/trust, uploaded photo, or paid request. |
| Generated OpenAPI / actual viewports / runtime acceptance / CI | Not generated, viewed, executed, or triggered; no passing result claimed. |

No package dependency/lock changes required a restore. The imported spec remains unchanged. No test scripts, integration harness, or migration were added. Lint/format/source review cannot establish compilation, cookies, SQLite/native behavior, UI accessibility, or browser acceptance.

## WP-04 integration gates before the next package

1. **Owner builds/runtime:** strict Angular template/TypeScript compilation, server build/current OpenAPI, HTTPS certificate/proxy trust, cookie/CSRF/session/logout/expiry, upload/retry/interruption, review/409 preservation, image fallback and polling remain unverified under the explicit no-build/no-test instruction.
2. **Viewport/device/accessibility:** no 375/768/1440 viewport, keyboard/screen reader, actual iPhone camera/HEIC flow, memory/performance, or network recovery was exercised. Mobile CSS and capture hints are source groundwork. Real phone/LAN hosting still requires the later trusted-HTTPS/owner-opt-in setup.
3. **Queue limits:** the queue is intentionally memory-only. Tab/session loss loses keys; cancellation cannot prove server rollback. Existing server idempotency and an inventory check are required before reselecting interrupted uploads. Native file admission is advisory; server limits remain authoritative.
4. **Carried backend gates:** prior schema integration, native image quality/recovery and real-model compatibility are unverified; true background removal remains unavailable and WR-04 incomplete. No migrations/schema upgrades or live smoke calls were authorized/executed.
5. **Package gate:** The owner accepted WP-04 and authorized WP-05. Browser and build verification remain deferred.

## Accepted WP-03 handoff (historical package scope)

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

## Actual verification for accepted WP-03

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

## Carried WP-03 integration gates

1. **Owner build/runtime:** compilation, current generated OpenAPI, fake/schema/error/quota/review flows, SQLite transactions/recovery, and authenticated API behavior remain unverified under the explicit no-build/no-test instruction.
2. **Existing-schema integration:** suggestion JobId/GenerationId/BaseItemVersion/ReviewStatus and ProviderCalls require an owner-managed, data-preserving schema update, in addition to prior WP-02 changes. Migrations/upgrades are excluded; EnsureCreated cannot upgrade an existing database. Do not discard data to bypass this gate.
3. **Real integration:** no model selected, credentials installed, consent enabled, photo sent, or live call made. The owner must verify current model image/strict-schema support and separately authorize a bounded smoke check with a synthetic or explicitly approved image. Fake output is not evidence of live capability.
4. **Consent/UI:** host-owner opt-in/disclosure is implemented through configuration. Browser consent/settings remains WP-09; WP-04 now provides wardrobe/review UI source. No public hosting is authorized.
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
7. **UI and later features:** WP-04 now provides the wardrobe/upload/login UI source with owner-run HTTPS setup; runtime/browser acceptance remains unverified. Stylist, trips, backup/restore, actual phone hosting, and public hosting remain later work.

## Accepted package history

The imported build specification remains byte-for-byte unchanged (SHA-256 EA4BAFC052AD19870862307E4A9A762B7393CF35A79B4DDE65F63AA67752758C). WP-00 established the scaffold/contracts/config/CI and was accepted at 0ec6ed3. WP-01 established the owner/schema/authentication/private-path foundation and was accepted/committed as 1234f97. WP-02 established private upload/catalog/image jobs and was accepted/committed as abb65c5. WP-03 established opt-in recognition/versioned review and was accepted/committed as 265c6fe. Earlier restore/client lint/format/source/secret checks are historical; no build/runtime success is retroactively claimed. Historical no-build discovery executed zero tests and is not a passing suite.
