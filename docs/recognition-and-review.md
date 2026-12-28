# WP-03 clothing recognition and review

Status: WP-03 accepted by the owner and committed as 265c6fe. No builds, tests, application startup, image processing, database changes, or live provider calls were performed. Runtime acceptance remains with the owner. WP-04 now supplies [browser review source](browser-wardrobe.md) against this contract.

## Modes and consent

WARDROBE_AI_MODE defaults to disabled. Upload creates an explicit failed/unavailable Tagging job; the Original and manual edit/approval remain usable. No network-capable adapter is resolved for disabled or fake mode.

Development/Testing can explicitly select fake. WARDROBE_FAKE_VISION_SCENARIO accepts valid (default), invalid, timeout, or unavailable. Valid returns deterministic, clearly labelled fake metadata with every field uncertain; it does not inspect image pixels. Invalid simulates an unknown category; timeout/unavailable simulate bounded transient failures. These are adapters, not a test suite or a claim that scenarios were executed. Fake mode is rejected in other environments.

Real mode selects the OpenAI Responses adapter. It remains unavailable unless all of these are configured privately by the host owner:

- WARDROBE_AI_MODE=real.
- WARDROBE_AI_API_KEY: a valid private provider key.
- WARDROBE_VISION_MODEL: an owner-selected model verified against current provider documentation to support image input and strict structured output.
- WARDROBE_ALLOW_CLOUD_PHOTOS=true, after the owner reviews the disclosure below and accepts possible provider charges.

No model is selected by default, and availability reports configuration readiness, not verified model capability or provider health. Missing consent/credentials/model produces a safe unavailable status, not an application startup failure. Settings are read at process startup; restart to apply changes. There is no HTTP endpoint to expose secrets, choose a provider, or enable consent. The configuration flag records host-owner opt-in; browser settings/consent UX remains WP-09. No flag/key/model was enabled by this implementation.

When enabled, new uploads automatically queue recognition; an explicit Tagging retry also authorizes a new bounded job. Existing disabled jobs do not silently requeue merely because configuration changed.

## Cloud photo disclosure and request limits

Only a newly pixel-encoded sanitized PNG derived from the private Original is sent. Its maximum long edge is 1024 pixels without upscaling and encoded size at most 5 MiB. Its temporary private object is reference-checked and removed after loading. The request contains static clothing instructions, the image as an inline data URI, the selected model, and the strict schema. No filename, storage path, owner ID, wardrobe notes, private image URL, or entire wardrobe is included. Visible identifying details in the pixels can still be personal data; metadata stripping does not anonymize a photo.

The fixed destination is https://api.openai.com/v1/responses. Redirects and cookies are disabled; no external image URL, arbitrary provider URL, tools, or model actions are accepted. The request uses store:false. This disables Responses application-state storage; it does not promise zero provider retention, eliminate abuse-monitoring logs, or replace the provider's account-specific data controls. Review the current [OpenAI data controls](https://developers.openai.com/api/docs/guides/your-data) before enabling processing.

The HTTP adapter makes one attempt per invocation, with a thirty-second cooperative deadline, at most 8 MiB request JSON, 256 KiB response, and 2048 output tokens. The durable worker retains its sixty-second cooperative operation budget and five-minute fenced lease. Native image preparation is not forcibly interruptible. No live request or model smoke check occurred.

Request format follows official [image inputs](https://developers.openai.com/api/docs/guides/images-vision) and [structured outputs](https://developers.openai.com/api/docs/guides/structured-outputs). Model compatibility must be verified separately before an explicitly consented live smoke check. Do not assume every model accepts these options or that a token cap guarantees useful output.

## Structured suggestions and uncertainty

Application owns the embedded version-1 clothing-suggestion.schema.json and typed contracts; Infrastructure owns adapters, HTTP, persistence, and jobs. Every result, including fake output, passes independent local validation before storage. All fourteen properties are required, unknown/duplicate properties and numeric/unknown enums are rejected, strings and collections are bounded, and the UTF-8 JSON cap is 32 KiB. Known category/colour casing and separators normalize; gray/multicolor map to Grey/Multicolour. Seasons normalize/deduplicate; uncertainty names are a bounded unique set of the twelve editable suggestion fields. No calibrated numeric confidence is claimed.

The provider is told to use null/Unknown/Other and uncertainty rather than invent unreadable brand, size, or material. Completed non-refusal structured output is required. Invalid, oversized, refused, or incomplete output fails safely without automatic schema repair. Provider text is untrusted display data: future UI must render text, never HTML, commands, links to fetch, or actions.

A suggestion is stored separately from ClothingItems with source/provider/model/schema, job/generation ID, base item version, Pending/Approved/Discarded status, and review timestamps. Fake records explicitly identify Fake/deterministic-v1. Job completion changes Draft to NeedsReview only if the item version is still unchanged and the item is neither Ready nor archived. It never applies proposed metadata or downgrades Ready. A completion following an owner edit retains a stale separate proposal.

## API review workflow

Authenticated, no-store endpoints use the existing HTTPS session and CSRF rules. Recognition mutation bodies are capped at 16 KiB.

| Method | Path relative to /api/v1 | Contract |
|---|---|---|
| GET | /recognition/status | mode, provider, optional modelId, isAvailable, sendsPhotos, unavailableCode, safeMessage; no key or internal configuration. sendsPhotos describes the real adapter's capability, even while unavailable. |
| GET | /clothes/{id}/suggestions | Latest twenty by CreatedUtc/Id descending, with typed fields, uncertainty, provenance, reviewStatus, baseItemVersion, isStale, isFake, timestamps. Detail also includes these suggestions. |
| POST | /clothes/{id}/suggestions/{suggestionId}/approve | expectedVersion plus optional manual corrections using the existing edit DTO; returns current detail. |
| POST | /clothes/{id}/suggestions/{suggestionId}/discard | expectedVersion; returns current detail. |
| POST | /clothes/{id}/jobs/retry | {operation:"Tagging"} creates a missing legacy job or reuses a failed/cancelled/succeeded Tagging job; 202. |

Approval locks/checks the owner-scoped item and requires both current expectedVersion and a matching proposal baseItemVersion. A stale proposal returns 409/suggestion_stale; an old expectedVersion returns 409/stale_version. Reviewed proposals return 409/suggestion_already_reviewed. Inaccessible records return the same 404. There is no cross-owner review or client-supplied owner/provider/schema/internal-path field.

Approval applies only meaningful, certain proposal fields, followed by explicit owner corrections, then marks Ready. Null, Unknown, uncertain fields and Other category never erase known values; existing owner notes are preserved unless explicitly corrected. To accept an uncertain value, supply it explicitly as a correction. Optional null clearing still works in owner corrections. Price, currency, and availability are never inferred.

Discard records the decision without applying fields. If no current pending suggestion remains, NeedsReview becomes Draft; Ready stays Ready. Manual PATCH/approve remains independent of recognition availability and marks Ready. Any owner metadata save increments the version, making older pending proposals stale. The owner may manually copy selected stale fields into a current-version edit.

WP-04 now exposes review/fake/uncertainty/stale/unavailable states and manual fallback in source. It preserves dirty form baselines and sends only deliberate corrections for proposal approval. Browser/runtime behavior remains unverified; no passing frontend flow is claimed.

## Attempts, quota, and safe usage metadata

The existing durable job owns claim/attempt/lease fencing. Transient timeout/network/429/5xx errors retry at most three total automatic attempts (or the smaller configured limit) with exponential delay. Valid Retry-After up to one day is respected; longer backoff requires manual retry. Permanent credentials/configuration/schema/refusal errors do not auto-retry. A successful result is stored atomically with fenced job completion, unique by owner/generation token. Explicit retry begins another bounded attempt budget; a running/pending job cannot be duplicated.

WARDROBE_MAX_PROVIDER_CALLS_PER_HOUR defaults to twenty external invocations per owner in a rolling hour. A fenced SQLite write transaction reserves a ProviderCalls row and checks quota before contacting the provider. Failed, timed-out, or outcome-unknown reservations remain counted; a crash after reservation can conservatively consume quota without sending a request. Concurrent reservations serialize. Fake records do not consume external quota. Exhaustion defers the job until the oldest reservation expires, subject to its remaining attempt budget. This is an invocation budget, not a monetary spending guarantee; configure provider-account spending controls separately.

ProviderCalls stores only owner/job IDs, provider/model identifiers, times, duration, optional input/output token counts, external flag, and a safe code. Logs contain provider, duration, token counts, safe code, and trace ID. No prompts, images, raw provider responses, keys, or user exception messages are stored/logged. Crash-unknown outcomes remain nullable. Cleanup removes audit records older than thirty days. Suggestions retain only validated canonical fields for review, not raw provider envelopes.

## Integration gates

Existing databases require a separate data-preserving schema update for suggestion job/generation/base-version/review-status columns and ProviderCalls plus keys/indexes/constraints. No migrations or automatic upgrades are provided or executed. Fresh setup includes the current model but has not run.

Compilation, generated OpenAPI, fake/disabled behavior, provider parsing/usage/quotas, SQLite concurrency/recovery, real model compatibility, and browser review remain unverified. The owner excluded builds/tests; the separately consented live smoke check is also deferred. Background removal remains unavailable from WP-02 and is not completed by recognition. WP-04 browser source has its own pending owner verification; WP-05 has not started.
