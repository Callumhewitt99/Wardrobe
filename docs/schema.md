# Persistence model — WP-02

Status: implemented in source; database initialization and round trips have not been executed. No migrations or tests are added or run, per owner instruction.

EF Core SQLite **10.0.16** stores private data in DATA_ROOT/wardrobe.db. Foreign keys are explicitly enabled in every connection. Normal API connections use ReadWrite mode, so authentication cannot silently create an empty database. The host-only owner setup command selects ReadWriteCreate and invokes EnsureCreatedAsync for an initial schema. Application startup never initializes or upgrades the database.

## Tables and ownership

| Table | Key / relationship |
|---|---|
| Owners | UUID Id; unique SingletonKey constrained to 1; password hash, security stamp, UTC creation time, version, Europe/London and GBP defaults. Preference fields live on this row; there is no separate OwnerPreference table. |
| OwnerSessions | UUID Id; OwnerId FK; owner security-stamp snapshot; UTC creation/expiry; expiry index. Additional operational table for revocable cookies. |
| UploadAttempts | UUID Id; unique OwnerId + IdempotencyKey; request hash, optional owned item result, reservation token/lease, expiry and UTC timestamps. |
| ClothingItems | UUID Id; OwnerId; metadata and controlled values; positive application-managed Version; index on owner/archive/review/availability/category. |
| ClothingImages | UUID Id; owned item FK; unique ItemId + Kind for the P0 one-primary-original model; private storage key, MIME, dimensions, size, checksum. No image files are created by WP-01. |
| ProcessingJobs | UUID Id; owned item FK; operation, status, attempts/lease/times/errors; unique item/operation and status/next-attempt indexes; lease token/status concurrency; bounded attempts. A single hosted worker handles image operations. |
| ClothingSuggestions | UUID Id; owned item FK; schema, JSON suggestion/confidence, source/provider/model, review timestamps. No provider is implemented. |
| Outfits | UUID Id; OwnerId; version, occasion/weather/explanation/notes/source. |
| OutfitItems | Composite OutfitId + ClothingItemId; owned parent/item FKs; one non-accessory slot per outfit via a filtered unique index. |
| WearEvents | UUID Id; OwnerId; calendar WornDate and optional owned OutfitId; owner/date index. |
| WearEventItems | Composite WearEventId + ClothingItemId; independent item snapshots with owned FKs. |
| Trips | UUID Id; OwnerId; version, destination, calendar dates, preferences; owner/start index; 1–14-day constraint. |
| TripDays | UUID Id; owned TripId; unique trip/calendar date; activities/manual weather. |
| TripDayOutfits | UUID Id; owned TripDayId; unique parent/SortOrder; order 0 or 1 permits at most two per day. |
| TripDayOutfitItems | Composite TripDayOutfitId + ClothingItemId; owned FKs; one non-accessory slot per outfit. |
| PackingEntries | UUID Id; owned trip/item FKs; unique generated trip/item; generated clothing quantity 1 or separate nonempty manual label and quantity 1–9999. |

Every child/join row carries OwnerId in addition to the normative logical fields. Composite foreign keys (parent/item ID + OwnerId) reference alternate keys on their parents, preventing cross-owner joins in the database. This is groundwork for safe queries, not a claim of multi-tenant support; the unique singleton constraint permits only one owner.

Every owner-owned DbSet has a context-bound global query filter. Anonymous context queries return no owned rows. API code obtains the owner from the validated cookie, never from JSON or query parameters. Explicit filter bypasses are limited to the infrastructure identity services: anonymous password verification, local owner setup/reset, and session validation/revocation/expiry cleanup.

Writes enforce current ownership, immutable OwnerId, positive/incremented versions, UTC instants, bounded fields, controlled enum values, and normalized seasons. A narrowly scoped internal exception permits only Owner/OwnerSession identity writes. Application code must use scoped interfaces and must not introduce arbitrary IgnoreQueryFilters or bulk updates/deletes for user resources.

## Storage conventions and constraints

- UUIDs are opaque IDs. Controlled enum columns store canonical strings with SQL check constraints. Enum collections store JSON arrays of canonical strings with EF value comparers. JSON fields have json_valid constraints.
- DateTime instants must be UTC; the EF converter restores UTC Kind on read. DateOnly wear/trip dates use SQLite's native EF date mapping and never go through UTC conversion.
- Monetary amounts use nullable integer minor units plus a three-letter currency; both must be supplied together, and prices cannot be negative. No decimal/double money conversion.
- Version is a concurrency token, managed by SaveChangesAsync. Call ConcurrencyConflictException.RequireVersion after the owner-scoped read and before applying an expectedVersion update. A stale expected version produces 409/stale_version with currentVersion. EF write races also map to 409, with the current version when it can be read for the active owner.
- Relationships keep explicit historical wear snapshots. Clothing referenced by history cannot be hard-deleted. Deleting an outfit later requires explicitly clearing its optional WearEvent link before deletion, while preserving WearEventItems.
- Schema records do not implement eligibility, upload processing, outfit generation, wear logging, or trip planning use cases; those remain in their packages.

## Schema lifecycle

EnsureCreatedAsync is a fresh-schema bootstrap, not an upgrade mechanism. It does not add tables/columns to an existing schema. No migration, drop, delete/recreate, destructive reset, or implicit upgrade is configured. Future schema changes require a separate data-preserving upgrade decision; do not delete user data as an upgrade workaround.

The owner requested no builds or tests. SQL generation, initialization, referential behavior, date/enum round trips, concurrency, and authentication have not been executed. This document describes intended code behavior rather than verified database behavior.

WP-02 adds UploadAttempts, ProcessingJobs.LeaseToken, and the unique current item/operation index. An existing WP-01 database needs a separate data-preserving schema update before the new pipeline is usable. No migrations or upgrade command were added or run. Fresh-schema setup from the current model includes these definitions, but has not been executed.
