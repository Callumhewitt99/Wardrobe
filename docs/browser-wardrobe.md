# WP-04 browser wardrobe

Status: implemented in source on wp-04-wardrobe-frontend. WP-03 was accepted and committed as 265c6fe. No builds, tests, application startup, certificate export/trust, database commands, browser sessions, photos, or real provider calls were run during WP-04. Lint/format/source checks are not runtime acceptance.

## Routes and presentation

| Route | Source behavior |
|---|---|
| /login | HTTPS-only owner password form, session restoration, safe credential/CSRF/connection errors, local return-route allowlist. |
| / | Authenticated Today page with actual inventory/review counts and recent garments, plus add/browse links. No invented inventory or outfits. |
| /wardrobe | Authenticated product grid, search and category/colour/season/formality/availability/review/archive filters, URL-backed pagination, loading/error/empty states. |
| /wardrobe/add | Separate file picker/camera capture, sequential multi-garment upload queue, per-file progress/failure/retry and links to saved items. |
| /wardrobe/:id | Private Original/Thumbnail/Processed views with original/text fallback; metadata save/approval, separate suggestion review/correction/discard, durable job statuses/retry, archive/restore. |
| /more | Navigation and privacy/scope information; no provider settings or backup controls. |

Stylist and Trips are labelled unavailable in the one responsive navigation. They have no enabled route or fake content. Saved outfits/settings/planning remain later packages. Desktop uses the sidebar; below 960 CSS pixels the same navigation becomes a four-entry bottom bar, with safe-area spacing. Today remains reachable through the wordmark and More. This has not been viewed on a device or browser.

The design preserves the original warm paper/charcoal/green palette, local Georgia/Segoe UI font pairing, and arched brand detail. It adds real product-image space, restrained borders, and consistent forms without external fonts, stock photos, analytics, or new UI dependencies.

## Sessions, CSRF, and private state

All application routes except /login use an owner guard. The server remains authoritative; a client guard is not an authorization boundary. Sessions use existing Secure/HttpOnly/SameSite Strict cookies, and all API URLs remain relative to the browser origin. No CORS or token-in-localStorage workaround is introduced.

The browser restores /auth/me, bootstraps /auth/csrf before a mutation, sends X-XSRF-TOKEN, and clears/refetches CSRF after login/logout. A missing/expired CSRF rejection is replayed once only when the server explicitly returns csrf_invalid; no ordinary network failure, login rejection, timeout, upload failure, or stale write is automatically replayed. Concurrent bootstrap requests share a bounded in-memory token fetch. Identity changes fence old token responses.

A protected 401 clears session state and redirects to sign-in. A request captures the session revision so an old 401 cannot invalidate a newer login. Password fields clear on submit; raw response bodies/errors are not displayed or logged. Logout clears local queue state and the current route; an already-invalid logout session is treated as signed out. A failed network logout is reported without claiming server revocation succeeded.

The owner summary, CSRF cache, upload queue, and unsaved form state are memory-only. Session transitions clear queued file references; route destruction removes detail state. No local/session storage, IndexedDB, service worker, persistent photo cache, provider key, public image path, or client analytics is added. The existing API's private/no-store image headers remain essential.

## Queue limits and interrupted uploads

Each photo creates one garment; there is no closet segmentation or multi-photo grouping. The native capture hint is environment, but device support and actual JPEG/HEIC camera output are unverified. HEIC/HEIF gets conversion guidance.

Client admission allows up to twenty entries and 150 MiB of held file bytes, each nonempty JPEG/PNG/WebP at most 15 MiB. Extension/MIME checks are advisory; the server still validates signatures, decoding, configured limits, metadata removal, and authorization. No local preview decoding or object URL is needed. A neutral multipart filename is sent instead of the local filename.

One upload runs at a time through Angular's XHR backend for actual progress events. Percentage may be indeterminate when the browser does not provide a total. Sending all bytes is distinguished from the server confirming persistence. File bytes are released after a successful result; local filename/status remain until removed or the session ends.

Each queue entry creates one UUID idempotency key. The file and normalized name freeze at first attempt. Stop/error/timeout retains the same key and file for explicit retry; entries older than twenty-three hours cannot retry, conservatively below server retention. Concurrent selection of an already-listed file fingerprint is rejected as a convenience, not a server identity check. A retry never uses a newly generated key.

The queue survives SPA route changes, not tab reload, closing, sign-out, or session expiry. A native beforeunload warning protects held files. Stopping a request cannot prove the server stopped: it may already have stored a garment. Retrying the same entry reconciles with server idempotency. After losing the queue, inspect the wardrobe before selecting interrupted photos again. Removing an entry removes only local queue state, never the server garment.

Recognition mode is fetched before enabling upload/retry controls. Disabled/unavailable modes keep manual metadata usable; fake mode is explicit. Enabled real mode displays the provider/cloud-photo disclosure from the owner's host configuration. This UI cannot enable cloud consent or expose keys; settings remains WP-09. No live calls or mode changes were made by implementation.

## Metadata and suggestion review

Typed contracts mirror the current C# DTOs and controlled values. The handwritten TypeScript contracts are not represented as generated OpenAPI. Native labelled forms avoid another dependency while retaining browser validation. The editor sends differences and explicitly edited fields plus expectedVersion, including null clearing. An untouched, unchanged field does not override a selected suggestion; a field deliberately edited back to its baseline still records an owner correction.

Suggestions are separate and show source/provider/model, fake status, Pending/Approved/Discarded state, uncertainty, staleness, and values rendered as text. Choosing a suggestion does not fill or save fields. The owner compares it, types corrections, and explicitly approves; uncertain/unknown proposal values preserve known values under the existing server rules. Manual save/approval works without a suggestion or provider.

Background polling updates saved detail state, never a dirty editor's baseline. A new saved version produces a warning; 409 preserves unsaved edits. The labelled reload action discards the form only after a successful saved read, with editing disabled while it is pending. Approve/discard/archive/restore use the saved/current version required by the corresponding endpoint. Archive/restore are blocked while there are unsaved edits. Navigation/tab-close prompts protect dirty forms; sign-out/session expiry clears them.

Prices use the selected currency's Intl minor-unit scale with decimal-string/BigInt parsing, not floating-point multiplication. Browser numeric edits require safe integer versions/prices; unsupported numeric precision is rejected. Server money/enum/length validation still applies. Locale/currency behavior is unverified on actual target browsers.

## Processing and image fallback

Initial detail loads through the existing API. While jobs are Pending/Running, the visible item polls /jobs approximately every two seconds, fetching detail when job state changes. Hidden tabs issue no polling requests; terminal status, navigation, errors, and mutations stop or cancel reads. Refresh resumes stopped polling. A failed poll keeps saved detail and unsaved edits, with a visible safe error.

In-flight reads cancel before mutations; route changes cancel reads and mutation subscriptions. This prevents a stale response repainting a later item or save. Cancelled/timed-out requests may already have committed server-side, so the UI never claims cancellation rolled back data.

Image URLs are restricted to the private relative image endpoint. Detail prefers the Thumbnail when available until the owner explicitly chooses a view. Failed derivatives try the Original; a missing/failed Original produces a text fallback and retry action. Catalog thumbnails can request the item's Original on failure. Derivative completion/explicit retry changes the image request URL without changing the private endpoint; tagging-only updates do not force an Original reload. Full-size sanitized Originals can be large, so target-device network/decode memory still needs measurement. Background removal remains explicitly unavailable; no fake Processed view is enabled.

Jobs show operation/status/attempts/next attempt/safe failure. Eligible failed/cancelled jobs can retry; successful Tagging can explicitly regenerate only when recognition reports available. Pending/running work cannot be duplicated. Retry acts on the existing garment; it never calls upload again.

## HTTPS development and deferred verification

See README for owner-run certificate setup and npm start. The HTTPS profile binds localhost:4200 and proxies /api/** to https://localhost:7080 with secure:true and changeOrigin:false. Node must trust the API's certificate through NODE_EXTRA_CA_CERTS at process start; browser trust is separate. Never disable TLS validation. The HTTP start:preview profile is only an inaccessible-sign-in notice/preview and cannot submit a password.

Official [Angular HTTP setup](https://angular.dev/guide/http/setup), [interceptors](https://angular.dev/guide/http/interceptors), [dev-server options](https://angular.dev/cli/serve), [proxy matching](https://angular.dev/tools/cli/serve#proxying-to-a-backend-server), [.NET development certificates](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs), and [Node certificate trust](https://nodejs.org/docs/latest-v24.x/api/cli.html#node_extra_ca_certsfile) informed the source configuration. Installed Angular declarations confirm withXhr and reportUploadProgress. No server, browser, certificate, or fixture was launched to verify them.

Owner build/strict-template checking, actual certificate/proxy/cookie/CSRF behavior, upload/retry/restart flows, keyboard/screen reader behavior, 375/768/1440 CSS-pixel views, iPhone capture, memory/performance, and private fallback remain unverified. Existing schema/native/background-removal gates from prior packages remain. WP-05 has not started.
