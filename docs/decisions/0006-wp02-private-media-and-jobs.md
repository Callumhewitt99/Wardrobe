# ADR 0006: WP-02 private upload, local decoding, and fenced jobs

Date: 2026-12-27
Status: Accepted by owner; builds/tests/runtime checks not executed

The owner accepted WP-01, requested its commit, and authorized WP-02 on a new branch with no builds or tests. Accepted WP-01 was committed as 1234f97; continue on wp-02-wardrobe-upload. No acceptance claim is inferred for unrun checks.

Use pinned [SkiaSharp 4.159.0](https://www.nuget.org/packages/SkiaSharp/4.159.0) and matching headless Linux native assets for local JPEG/PNG/WebP validation and derivative generation. NuGet metadata verified the releases and MIT license; official [codec](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skcodec) and [sampling](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skbitmap.resize) APIs and installed XML references were consulted. No Python, model download, paid service, external image URL, or cloud photo call is introduced.

Keep a full-size sanitized Original as losslessly encoded PNG from an oriented sRGB pixel bitmap. Do not retain raw metadata-bearing bytes beyond private staging. The working format is 8-bit sRGB; explicitly reject 16-bit PNG, animation, and unusual resource-heavy dimensions rather than silently claiming full precision. Default encoded/decoded caps remain 15 MiB/25 MP, with a documented 16,384-pixel edge cap. Bound network uploads to two and native image work to one. Cooperative sixty-second cancellation cannot forcibly stop native calls; five-minute leases plus commit fencing protect database consistency when work outlives a lease.

Use an owner-scoped UploadAttempts record for transactional 24-hour idempotency and a recoverable reservation, rather than in-memory dictionaries. A completed retry returns the current representation of the same item; an in-progress retry returns a safe conflict rather than blocking indefinitely.

Use the existing durable ProcessingJobs table with a unique current item/operation and a lease token/concurrency check. The hosted worker makes explicit, limited system queries and switches to a fixed owner scope for processing. Replace derivatives atomically by item/kind under a fenced write transaction. Never modify owner metadata from an image job. An explicit retry reuses the record and resets its bounded automatic-attempt budget.

No real background-removal adapter exists yet. Disabled and fake modes produce truthful unavailable results with no Processed image. This is degraded operation and leaves WR-04 incomplete. Recognition stays in WP-03; manual edits and approval are authoritative now.

Metadata PATCH uses typed request properties whose setters record presence. Omitted fields remain unchanged; explicit null clears nullable fields. Unknown JSON properties are rejected. Required metadata cannot be cleared; seasons are normalized, money/currency paired, and stale versions rejected. An explicit owner metadata save or approval marks the item Ready; uploads start Draft.

The direct migration exclusion remains active. Only entity mappings/schema documentation change. Existing databases need an owner-managed, data-preserving upgrade before using the new fields/table; no automatic alter/drop/reset or migration is run. Native image quality, runtime endpoints, job crash recovery, and generated OpenAPI remain unverified because builds and tests are excluded.
