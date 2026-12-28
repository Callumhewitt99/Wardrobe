# WP-02 upload and durable image processing

Status: implemented in source; no builds, tests, application startup, actual image decoding, database upgrade, or quality checks were performed. This is the intended behavior, not a report of working runtime acceptance.

## Upload contract and privacy

POST /api/v1/clothes requires a valid owner session, the X-XSRF-TOKEN header, and a nonempty UUID Idempotency-Key. Send multipart/form-data with exactly one image file named image and an optional name. Supplied filenames, content types, paths, owner IDs, and storage keys are not trusted or persisted as file paths. Unknown form fields/files are rejected.

The default file limit is 15 MiB, decoded pixels 25 million, and decoded long edge 16,384 pixels. The HTTP body cap adds 64 KiB for multipart framing. Form buffering stays in RAM up to the body cap, with at most two concurrent upload requests and no queue. BufferBody is off. The application then copies bounded bytes into a randomly named private staging file. No accepted upload should spill into ASPNETCORE_TEMP under this configuration; this has not been exercised on the target host.

Only JPEG, PNG, and WebP signatures plus matching native codec formats are accepted. Corrupt/incomplete decodes, animated images, excessive dimensions, and 16-bit PNG are rejected. HEIC/HEIF receives actionable 415 guidance. Standard 1/2/4/8-bit PNG is expanded to the sRGB pixel working format; 16-bit PNG is explicitly unsupported rather than silently reduced. More exotic JPEG/HDR formats are not claimed verified.

SkiaSharp 4.159.0 and the matching headless Linux native assets are pinned. The local decoder checks dimensions before allocating the full pixel buffer. A shared gate permits one native image operation at a time across uploads and jobs. Orientation is normalized, pixels decoded into an 8-bit sRGB working bitmap, and a new lossless PNG is encoded without copying source EXIF/GPS/IPTC/XMP or arbitrary source chunks. Colour/orientation/metadata behavior still needs owner verification. Native calls are not forcibly preemptible; cancellation is checked between calls and during async IO.

The stored Original means the full-size sanitized representation, not a byte-for-byte copy of the upload. It may be larger than the source file. SHA-256, dimensions, MIME type, and byte count describe the sanitized output. Raw input is deleted after processing/failure. A crash can leave private staging files until the cleanup grace period.

## Idempotency and atomic publication

UploadAttempts stores owner + key + request hash + optional resulting item ID, a reservation token/lease, UTC times, and expiry. The hash combines actual raw bytes and the normalized name; content type and filename do not affect identity. Retention is 24 hours after successful finalization.

- An identical completed retry returns the same item ID with its current details/jobs.
- A different byte stream or normalized name under the same key returns 409/idempotency_conflict.
- A concurrent in-flight request returns 409/upload_in_progress and Retry-After: 2. Its 10-minute lease is recoverable.
- Failed validation creates no garment/image rows. A reserved failed key retains its request hash until expiry, and identical content can retry.
- A stale reservation cannot finalize over a newer token.

Normalized output is moved atomically from staging to a new opaque objects/UUID.png key on the same data volume. A fenced SQLite transaction links the Draft item, original image, jobs, and idempotency result. Failed/uncertain commits trigger a reference check before removing an object; if that check fails, retain the object for later cleanup. No reused key duplicates the garment or queues a second current job.

## Jobs and fallback behavior

One hosted worker polls durable records approximately every two seconds. It uses narrowly scoped system queries to claim due jobs across owners, then processes under a fixed owner context derived from the claimed record, never from request data.

Claims increment attempts atomically and set a unique lease token plus a five-minute lease. The nominal operation timeout is sixty seconds and cooperative; it cannot interrupt a running native codec call. Claims/retries/completions are fenced by token. Completion acquires a SQLite write transaction before replacing the current derivative row, so an expired worker cannot overwrite a newer claim's result.

Thumbnail output preserves aspect ratio and has a maximum 480-pixel long edge without upscaling. One image row per item/kind and one job per item/operation are enforced. A replacement changes only the derivative record and storage key; it does not edit garment metadata, approval, or availability. The image-row ID and original row creation time remain stable on replacement. Old files are removed only after a successful database commit and reference check.

Transient storage/timeouts retry with bounded exponential delays, at most three automatic attempts (or the configured smaller limit). Permanent errors/configuration problems do not auto-retry. An expired final-attempt lease becomes Failed. Shutdown leaves a running lease recoverable. An explicit owner retry reuses the failed/cancelled job and begins a new bounded attempt budget; it never duplicates the garment.

Background removal is deliberately unavailable in both disabled and fake mode. Upload records an explicit failed/unavailable operation, preserves the Original, and creates no Processed image. Fake mode returns a deterministic fake-unavailable code. This is not a crop/resize represented as background removal and is not WR-04 completion. WP-03 also records a Tagging operation, pending only when recognition is available, otherwise failed with a safe unavailable/consent/configuration reason. Manual metadata editing/approval remains available after any failure. See [recognition/review](recognition-and-review.md) for explicit consent, sanitized 1024-pixel input, separate proposals, and bounded provider calls.

## Cleanup and private reads

Every ten minutes, cleanup expires old idempotency records and considers up to 100 generated staging/object files per pass. Staging grace is one hour; object orphan grace is twenty-four hours. Only generated UUID temporary names and valid opaque object keys are eligible. Referenced objects are never intentionally removed; failed reference checks retain files.

WP-03 cleanup also removes metadata-only ProviderCalls older than thirty days; it does not delete garment suggestions. A successful Tagging job may be explicitly regenerated by reusing its current operation row; history lives in separate versioned suggestions. Pending/running jobs cannot be duplicated, and unavailable recognition cannot be retried until its configuration is corrected.

Private directories reject reparse/symlink paths and apply the existing host-only permissions. The public repo ignore rules also cover generated objects/staging/key-ring layouts under custom data folders. Do not rely on ignore rules as authorization or a backup mechanism.

GET /images/{id} first looks up an owner-filtered image record, then opens the private object. Missing/inaccessible records return 404 without paths. Streams use accurate image/png, private/no-store, nosniff, and no client-supplied filename. There is no public static media mount.

## Remaining gates

Existing WP-01 databases need an explicit data-preserving schema update for UploadAttempts, ProcessingJob.LeaseToken/concurrency, and unique current-operation indexes. No migrations or upgrade command are provided or executed. EnsureCreated does not upgrade an existing schema; do not delete user data as a workaround.

The current WP-03 model additionally requires suggestion provenance/version/review fields and ProviderCalls, even when recognition remains disabled. See schema.md for the separate update gate.

Native codec availability, metadata stripping/orientation/colour fidelity, uploads, idempotency under races, restart recovery, stale versions, private reads, cleanup, and performance are unverified. No fixtures/test scripts were added. True background removal remains unavailable; WR-04 is a known release integration gap.
