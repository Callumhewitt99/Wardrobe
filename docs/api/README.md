# API contract

Base path: /api/v1. Controllers provide the source for generated OpenAPI; no handwritten document is presented as generated output.

| Method | Path | Access | Response |
|---|---|---|---|
| GET | /health | Anonymous, loopback HTTP/HTTPS | 200 {"status":"ok"}, no-store; process liveness only. |
| GET | /auth/csrf | Anonymous, HTTPS | 200 {requestToken, headerName}; antiforgery and XSRF cookies; no-store. |
| POST | /auth/login | Anonymous, HTTPS + CSRF | JSON {password}; 200 OwnerSummary plus secure session cookie; generic 401 invalid_login; 429 rate_limited; 503 owner_setup_required when the database is absent. |
| POST | /auth/logout | Authenticated, HTTPS + CSRF | 204; revoke current server session and expire session/CSRF cookies. |
| GET | /auth/me | Authenticated, HTTPS | 200 OwnerSummary; 401 without a valid session. |

OwnerSummary contains id, displayName, timeZoneId, currencyCode only. It never contains password hashes, security stamps, session IDs, keys, filesystem paths, or provider settings.

Authentication is unavailable over plain HTTP. Anonymous auth calls return 403/https_required and signed-out protected calls may be rejected with 401 before the transport filter. Health remains anonymous over HTTP. Owner setup and password reset run through the host console.

## CSRF lifecycle

1. On a trusted HTTPS origin, GET /api/v1/auth/csrf and retain the cookies.
2. Supply the returned requestToken in X-XSRF-TOKEN on login and all other unsafe calls. Angular can read the Secure, SameSite Strict XSRF-TOKEN cookie; the server's __Host-Wardrobe.Antiforgery cookie is HttpOnly.
3. Login sets __Host-Wardrobe.Session and expires both CSRF cookies. The response includes X-CSRF-Refresh: required. Make a new GET /auth/csrf after applying these cookies, before the next mutation.
4. Logout requires the signed-in token, removes the database session, and clears authentication/CSRF cookies. Fetch /auth/csrf again for the anonymous login state.

Tokens are tied to the active session ID as well as the framework's identity binding. Tokens from another/previous authenticated session are rejected. CSRF failures return 403/csrf_invalid with a safe retry message; anonymous retrieval does not bypass mutation checks. Do not persist auth tokens in localStorage.

Login accepts only application/json, at most 2 KiB, with a password of 1–128 characters for verification. Host setup accepts 12–128 characters. Missing/invalid input returns safe validation errors without echoing supplied credentials. The process-wide fixed-window budget defaults to five attempts per sixty seconds; it counts all login attempts and returns 429 plus Retry-After when available. There is no queue.

## Shared conventions

- camelCase JSON; canonical string enums with numeric inputs rejected; unexpected JSON members rejected.
- Opaque UUID IDs, UTC ISO 8601 instants, ISO calendar dates, positive application-managed versions.
- PagedResponse<T> establishes items/page/pageSize/totalCount for later resources (default 24, maximum 100, stable CreatedUtc + Id descending ordering).
- ConcurrencyConflictException.RequireVersion and EF concurrency tokens establish stale-write handling. 409/stale_version includes currentVersion when known from an authorized read.
- ProblemDetails/ValidationProblemDetails include code, safe detail, traceId and no-store. Status-only and handled exception errors use application/problem+json, including for browser Accept headers.
- All future application routes require authentication by default; all unsafe controllers validate CSRF. Owner scoping is server-derived, never accepted from the client.

In Development, /openapi/v1.json exposes generated controller metadata. The owner’s .NET build emits docs/api/wardrobe-v1.json via Microsoft.Extensions.ApiDescription.Server. WP-09 did not generate or verify the artifact. Runtime contract generation skips storage initialization.

## Wardrobe and images

All routes below require the validated owner session. All unsafe calls require X-XSRF-TOKEN. JSON bodies reject unknown fields, including ownerId and internal paths.

| Method | Path | Behavior |
|---|---|---|
| GET | /clothes | Search name/brand/subcategory; category, colour, formality, season, availability, reviewState, includeArchived, page/pageSize. |
| POST | /clothes | Multipart image + optional name and UUID Idempotency-Key; 201 item details with original/jobs, including on a completed identical retry. |
| GET | /clothes/{id} | Metadata, versions, private image URLs, safe current jobs, and latest twenty typed suggestions. |
| PATCH | /clothes/{id} | expectedVersion and supplied editable fields; preserves omitted fields, supports null clearing of nullable fields, marks explicit owner corrections Ready. |
| POST | /clothes/{id}/approve | expectedVersion and optional corrected fields; explicit Ready confirmation. |
| POST | /clothes/{id}/archive | expectedVersion; soft archive. |
| POST | /clothes/{id}/restore | expectedVersion; undo archive. |
| GET | /clothes/{id}/jobs | Current operation/status, attempt counts, next attempt, and safe errors; no leases/tokens/paths. |
| POST | /clothes/{id}/jobs/retry | JSON {operation}; 202 for failed/cancelled; Tagging also supports successful regeneration or missing legacy jobs; unique current operation. |
| GET | /images/{id} | Owner-authorized PNG stream, private/no-store and nosniff; no raw filename or storage key. |

Pagination defaults to 24 with a maximum of 100 and API page cap 1,000,000; ordering is CreatedUtc then Id descending. Archived records are excluded by default. Colour matches primary or secondary colour; a specific season also matches AllSeason. Search escapes wildcard characters and uses SQLite LIKE behavior (ASCII case-insensitive; no full Unicode case-folding claim). Queries and the static JSON-season SQL use bound parameters plus the context's owner filter.

Editable metadata: name, category, subcategory, brand, sizeLabel, material, primaryColour, secondaryColour, formality, seasons, warmth, availability, notes, purchasePriceMinor, currencyCode. Required controlled values/name cannot be cleared. Optional strings can be cleared with null; price and currency must be supplied or cleared together. Seasons are deduplicated/normalized. No reviewState, image, job, owner, ID, version counter, or path is accepted as editable metadata.

Every edit/archive/restore uses expectedVersion and returns the current representation. Stale writes return 409/stale_version. Missing or inaccessible owned resources return the same 404. There is no hard-delete endpoint.

Upload defaults: 15 MiB file plus 64 KiB framing, 25 MP, 16,384-pixel edge, still JPEG/PNG/WebP. Animated input, 16-bit PNG, unsupported formats (including HEIC/HEIF), corrupt input, and excessive sizes have safe actionable errors. Original/thumbnail output is normalized PNG. At most two upload requests and one native decoder operation run concurrently.

Idempotency keys are owner-scoped and retained for 24 hours. Different content/name returns 409/idempotency_conflict; an active identical request returns 409/upload_in_progress with Retry-After: 2. Unknown form fields/additional files are rejected. Raw filenames/MIME headers do not determine file paths or decoded formats.

Background removal can create a Processed derivative when the local mode is configured. Its retry returns a safe 503 when unavailable. Tagging retry returns a safe 503 with vision_disabled, vision_consent_required or vision_configuration_required when unavailable. Job failure retains the Original and manual review. [Upload jobs](../uploads-and-jobs.md) · [WR-04 contract](#wr-04-local-background-removal)

## Recognition and explicit review

| Method | Path | Behavior |
|---|---|---|
| GET | /recognition/status | Safe mode/provider/model/capability/availability; no credentials. Configuration readiness does not verify provider health/model support. |
| GET | /clothes/{id}/suggestions | Latest twenty typed field proposals, uncertainty, provenance, review status, base item version, isStale/isFake, timestamps. |
| POST | /clothes/{id}/suggestions/{suggestionId}/approve | expectedVersion plus optional manual corrections; apply meaningful certain fields then owner corrections, mark Ready. |
| POST | /clothes/{id}/suggestions/{suggestionId}/discard | expectedVersion; record discard without applying fields; last current pending proposal can return NeedsReview to Draft. |

All recognition routes require the owner session; mutations require CSRF and are capped at 16 KiB. Approval additionally requires the proposal's base version to match the current item. Conflicts return 409/stale_version, suggestion_stale, or suggestion_already_reviewed. Stale proposals remain readable and can be copied into a manual current-version edit. Null/Unknown/uncertain proposals preserve existing fields; owner corrections can explicitly clear nullable fields. No numeric confidence is claimed; uncertainFields identifies uncertainty. Ready/owner values are never changed by a background completion.

New uploads persist a Tagging job, pending only when recognition is configured/available, otherwise failed with a safe reason. Disabled/fake modes make no external calls. Real mode additionally requires private key/model configuration and host-owner cloud-photo opt-in; there is no enablement/secret-management endpoint. Pending/running duplicate retries return 409. Invalid schema/refusal/incomplete response fails without automatic repair; transient failures have at most three automatic attempts and bounded Retry-After handling. See [recognition/review](../recognition-and-review.md) for the complete schema, privacy, quota, and concurrency contract.

WP-04 supplies the browser wardrobe with owner-run same-origin HTTPS development setup. WP-05 adds the stylist, outfit and wear endpoints below. Controller OpenAPI generation remains deferred to the owner build.

## WP-04 browser consumer

The typed Angular client consumes existing endpoints without accepting client-supplied owner/internal fields. Native metadata forms send differences and explicitly edited fields plus expectedVersion; suggestion approval uses the same correction DTO. Untouched, unchanged fields do not override a proposal, but a deliberate edit back to its baseline remains an explicit correction. Stale responses cannot intentionally replace dirty form state, and 409 retains edits until explicit reload. All state-changing requests bootstrap session-bound CSRF; only csrf_invalid gets one automatic pre-action replay. Other mutations and upload errors require explicit retry.

Uploads send a neutral multipart filename, one file per request, and a stable UUID Idempotency-Key across retries. The client queue is bounded/in-memory and is not a persistent recovery mechanism after tab/session loss. Item pages poll lightweight /jobs while visible, fetching detail on job change and stopping on terminal/error/navigation. Private image URLs are relative/allowlisted and use cookie authorization. Browser guards are UX only; backend owner filters/validation remain authoritative. See [browser handoff](../browser-wardrobe.md) for exact limits, privacy, HTTPS setup, and unverified integration checks. No browser/API flow was executed during implementation.

## WP-05 stylist, outfits and wear

All routes use the existing owner session and safe no-store responses. Mutations require the session's CSRF token.

| Method | Path | Contract |
|---|---|---|
| POST | /stylist/generate | occasion, optional dressCode and weather, optional lockedItems and excludedItemIds, count 1–3. Returns 200 with source, suggestions and warnings. |
| POST | /outfits | name, occasion, items, optional dressCode, weather, explanation, notes and source. Returns 201 and the saved outfit URL. |
| GET | /outfits | page/pageSize. Returns paged saved details and current garment warnings. |
| GET | /outfits/{id} | Saved detail with version, timestamps, hydrated garments and warnings. |
| PATCH | /outfits/{id} | expectedVersion plus name, notes or a complete replacement items array. Returns 200. Explicit null clears notes. |
| DELETE | /outfits/{id}?expectedVersion=… | Removes the saved outfit and preserves historical wear item IDs. Returns 204. |
| POST | /wear-events | wornDate in YYYY-MM-DD, optional notes and exactly one of outfitId or itemIds. Returns 201 with the garment snapshot. |
| GET | /wear-events | Optional outfitId, clothingItemId, from, through, page and pageSize. Returns paged snapshots ordered by wear date, creation and ID descending. |

Selections use clothingItemId and slot. Save and replacement selections can also set isLocked. Generation treats every lockedItems entry as a lock. Suggestions use title, explanation and items. Hydrated items include clothingItemId, slot, isLocked, name, category, primaryColour, availability, reviewState, isArchived and a private imageUrl. For save, send only the selection fields from each hydrated item. Saved source is the owner's Manual or AI attribution and defaults to Manual. Rule-based and fake suggestions save as Manual. Generation source values are RuleBased, Fake and AI.

Weather is optional and manual. It accepts temperatureC from -60 to 60, precipitation Unknown/None/Rain/Snow/Mixed and source Manual. An omitted dress code becomes Unknown. The owner's default preference can still influence local ranking. Occasion is bounded to 500 characters. Generation allows at most ten locks and 100 distinct exclusions. Save/edit allow up to ten selected garments. Page size defaults to 24 and caps at 100.

An infeasible wardrobe returns 422/outfit_infeasible with missingCategories and remediation in detail. Top and Bottom form one route to completion and OnePiece is an alternative. A bad lock returns 422/invalid_locked_items. Saving an ineligible selection returns 422/outfit_items_unavailable and a slot/coverage violation returns 422/invalid_outfit. Refresh and retry if every proposal becomes invalid during generation (409/outfit_inventory_changed). Stale saved outfit edits return 409/stale_version with currentVersion. A concurrent generation request can return 429 while the current request finishes.

Generation and save are independent. Rule-based fallback returns at most one complete option with an explicit source. [Stylist and persistence details](../stylist-and-outfits.md)

WP-06 uses these existing endpoints from the authenticated browser. It requests ready, available wardrobe items by category for the lock picker. Cancel unsubscribes from the in-flight generation request. Saving maps hydrated items to their selection fields and keeps the submitted generation context. Edits and removal send the displayed outfit version. The wear form sends a calendar date and outfitId, then refreshes recent wear. [Browser workflow and verification](../browser-stylist.md)

## WP-07 trips and packing

All routes require an owner session. Mutations use the existing CSRF token. Every mutation other than create sends the current trip expectedVersion in the body or, for DELETE, in the query. A successful write increments that aggregate version.

| Method | Path | Contract |
|---|---|---|
| GET | /trips | page/pageSize, default 1/24, maximum page size 100. Returns summaries ordered by start date and ID descending. |
| POST | /trips | title, destination, startDate, endDate, optional timeZoneId, preferences and days. Returns the complete trip and its detail URL with status 201. |
| GET | /trips/{id} | Dates, version, preferences, day inputs and outfits, checklist, plan summary and warnings. |
| PATCH | /trips/{id} | expectedVersion with optional title, destination, startDate, endDate, timeZoneId, preferences, days and confirmRemovePlannedDays. Returns the updated trip. Explicit null clears timeZoneId. |
| DELETE | /trips/{id}?expectedVersion=… | Removes the trip and its dependent days, outfits and packing entries. Returns 204. |
| POST | /trips/{id}/generate | expectedVersion. Validates and replaces the complete generated plan, then returns the trip. |
| POST | /trips/{id}/packing | expectedVersion, label and optional quantity (default 1). Adds a manual extra and returns the updated trip. |
| PATCH | /trips/{id}/packing/{entryId} | expectedVersion and isPacked, with optional label and quantity for manual entries. Returns the updated trip. |
| DELETE | /trips/{id}/packing/{entryId}?expectedVersion=… | Removes a manual extra and returns the updated trip. |

Use YYYY-MM-DD dates for one to fourteen inclusive days. Each entry in days contains date and optional activityNotes, dressCode, weather, eveningActivityNotes and eveningDressCode. An evening activity requests a second outfit. A patch replaces inputs for just the dates in its days list. Use weather.lowC and weather.highC from -60 to 60, plus precipitation Unknown, None, Rain, Snow or Mixed. The preferences fields are allowClothingReuse, maxDistinctClothingItems and hasLaundryAccess.

Day outfits contain label, explanation, sortOrder (0 day, 1 evening) and hydrated garment selections. Packing rows contain id, source (Generated or Manual), clothingItemId when applicable, label, quantity, isPacked, useDates, isUnavailable and optional private imageUrl. Generated quantity is one and only its packed flag is editable. Manual quantities range from 1 to 9999. The plan summary includes generation time, providerSource when used, providerOutfits, localOutfits, needsRegeneration and warnings. The trip's separate warnings describe the current saved inventory and inputs.

A date change that removes planned days returns 409/trip_date_confirmation_required with dates. Confirm only after showing the affected dates. A stale write returns 409/stale_version, and a garment availability change during generation returns 409/trip_inventory_changed. Infeasible generation returns a 422 with dates where applicable. Timeout returns 504/trip_planning_timeout. A failed generation preserves previous outfits and packing. Date edits keep overlaps and prune generated entries that lose all use dates after confirmed removal. [Trip and packing behavior](../trip-planning.md)

WP-08 consumes these endpoints from the authenticated browser. It submits date strings as selected and uses the current trip version for each mutation. Date confirmation resubmits the captured request with confirmRemovePlannedDays. Packing checkboxes use the successful response as their saved state. A cancelled wait, ambiguous write or stale version prompts a reload before the next write. [Browser trip workflow](../browser-trips.md)

## WP-09 settings

| Method | Path | Access | Response |
|---|---|---|---|
| GET | /settings | Owner session over HTTPS | 200 with profile, provider status and hourlyCloudCallLimit. |
| PATCH | /settings/profile | Owner session over HTTPS + CSRF | 200 with updated profile. 400 for invalid preferences or unsupported host time zone. 409/stale_version if the version is out of date. |

Profile contains owner (OwnerSummary), defaultDressPreference (the Formality enum), allowClothingReuse and version. Updates require displayName, timeZoneId, currencyCode, defaultDressPreference, allowClothingReuse and expectedVersion. Names and time zone IDs are trimmed and limited to 100 characters. Currency takes three ASCII letters and is normalized to uppercase. The host validates time zone IDs against its own time zone data. The new version is returned after a successful save.

Each providers entry contains feature, configuredMode, activeMode, hostConsent (boolean or null), and detail. Modes describe local configuration readiness. Secrets, model identifiers, provider payloads and local paths stay server-side. Cloud consent changes through protected host configuration. Backup, restore and password reset are host console commands. [Owner hosting guide](../deployment.md)

## WP-10 wardrobe and weather

| Method | Path | Access | Response |
|---|---|---|---|
| GET | /wardrobe/statistics | Owner session over HTTPS | Paginated garment wear counts and optional cost per wear. includeArchived defaults to false. |
| PATCH | /clothes/{id}/favourite | Owner session over HTTPS + CSRF | Accepts expectedVersion and isFavourite. Returns the updated ClothingDetail. |
| PATCH | /clothes/laundry | Owner session over HTTPS + CSRF | Accepts inLaundry and items (1–50 distinct id/expectedVersion pairs). HTTP 204 after the entire batch succeeds. |
| GET | /weather/status | Owner session over HTTPS | configuredMode, activeMode and hostConsent. |
| GET | /weather/context | Owner session over HTTPS | Accepts location, startDate, endDate, optional placeId and refresh. Returns weather coverage with a date row for each requested day. |

Catalogue reads include isFavourite in summary and detail. The list accepts favouritesOnly. A favourite change leaves review and availability intact. Laundry accepts Available → Laundry or Laundry → Available for active garments. It checks every supplied version and rolls back the whole batch on any conflict. Other availability changes remain in the garment editor.

Statistics report id, name, isArchived, wearCount, purchasePriceMinor, currencyCode and costPerWearMinor. Monetary amounts use exact integer strings in minor units or null. Cost per wear is rounded half up, retaining each garment’s recorded currency. Counts use saved wear-event garment IDs, so editing an outfit preserves existing wear counts.

Weather lookup accepts 1–14 inclusive ISO calendar dates. Modes are Manual, Fake and OpenMeteo. Coverage is Manual, Unavailable, NoMatch, Ambiguous, OutsideCoverage, Partial or Covered. Ambiguous responses include alternatives with IDs for a follow-up request. A forecast includes source, retrievedUtc, expiresUtc, location and days. An uncovered day has weather=null. An optional contextId identifies fresh cached conditions for matching trip generation. PATCH/POST mutations retain the existing CSRF rules. GET weather lookup is bounded and requires explicit host opt-in for external requests.

POST /trips/{id}/generate still accepts expectedVersion and now accepts weatherContextId. The context must match the authenticated owner and trip destination and dates. Saved manual weather wins per day. If the selected context expires or becomes unavailable, generation uses manual or unknown weather and returns a warning. [Weather lookup, attribution and sharing](../wardrobe-enhancements.md#optional-trip-weather)

## WP-11 browser installation assets

When WARDROBE_BROWSER_ROOT is configured, the HTTPS browser host serves GET and HEAD for /manifest.webmanifest as application/manifest+json. It serves /threadkeep-192.png, /threadkeep-512.png, /threadkeep-maskable.png and /threadkeep-touch.png as image/png. These public files are only for browser installation and app identity. Installed windows use the existing session, CSRF and private image APIs. [Installation guide](../install-web-app.md)

## WR-04 local background removal

- GET /clothes/background-removal/status requires an owner HTTPS session and returns isAvailable, unavailableCode and a safe detail. Local availability reflects the host configuration. Model startup and mask failures appear on the job.
- POST /clothes/{id}/jobs/retry with operation=BackgroundRemoval uses the existing owner session and CSRF rules. An enabled host can retry a failed or cancelled job or queue one for a garment that has no record. Active jobs remain fenced against duplicate claims.
- Successful jobs return a separate Processed PNG in the authenticated clothing image list. The Original and Thumbnail keep their own entries. Unavailable configuration and inconclusive masks retain the original and are terminal until another owner action. Transient failures use the existing bounded retry policy. [Owner setup](../background-removal.md)

The release fixtures exercise these API contracts through loopback HTTPS, including leased job recovery, stale suggestion approval, and failed trip regeneration. The optional WR-04 case reads the original and derivative through the authenticated image endpoint. [Owner-run release verification](../release-verification-suite.md)
