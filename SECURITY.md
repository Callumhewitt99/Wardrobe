# Security

Threadkeep is a local application with release verification pending. Keep it private while verifying owner authentication, image access, recovery and device hosting. [Release readiness](docs/release-readiness.md)

A public source repository is separate from a publicly accessible application. Keep credentials, photos, databases, locations, logs, backups, Data Protection keys, and generated personal imagery out of Git. Ignore rules and secret scans are conveniences, not proof that data is safe to publish. Review staged changes.

Create/reset the single owner only through the interactive host console command, under the API's OS account. There are no public signup/reset endpoints or default credentials. Authentication requires trusted HTTPS, server-validated revocable sessions, Secure/HttpOnly/SameSite Strict cookies, CSRF tokens, and a process-local login rate limit. Do not disable certificate validation, forward credentials over HTTP, or manually weaken DATA_ROOT permissions.

Report a suspected vulnerability through the repository's private vulnerability reporting feature if the owner enables it. Do not publish credentials, personal data, or private deployment addresses in issues. Revoke leaked credentials immediately; removing them from the latest commit does not remove them from history.

No paid provider, analytics, external identity provider, public bind, migration, or automatic schema upgrade is configured. A real OpenAI recognition adapter exists but defaults off and requires explicit host-owner cloud-photo consent plus private model/key configuration. Disabled/fake modes make no external calls. Deployment defaults remain disabled AI/background processing and manual weather. CI has read-only repository permissions and receives no provider credentials.

Uploaded filenames and MIME headers do not control paths or decoding. Original/thumbnail PNGs are encoded from pixels, with raw uploads limited to private staging and deleted on completion. Native limits, permissions, metadata removal, and job-recovery behavior remain unverified. Background removal is unavailable and is never represented by a crop/resize. Private objects/staging/key-ring layouts are ignored even under custom data folders; review all staged files because ignore rules are not proof against disclosure.

Real recognition sends only a bounded sanitized/downscaled PNG with static instructions/schema to the fixed Responses endpoint. Visible pixels may still identify a person/location. store:false is not a zero-retention guarantee; review the provider policy and [recognition privacy notes](docs/recognition-and-review.md) before opting in. No raw prompts/photos/responses are persisted in usage logs. Canonical validated suggestions are untrusted text for review, never executable instructions. Version checks and explicit approval keep owner edits authoritative. Do not enable request-body/header capture or publish provider diagnostics containing personal content or credentials.

The browser uses server cookies and session-bound CSRF, never localStorage/sessionStorage/IndexedDB for secrets, photos, or drafts. Memory queues clear on session transitions and release file bytes after confirmed upload. Upload cancellation cannot prove server rollback; preserved idempotency keys support explicit reconciliation. Dirty forms are separate from polling state, and version conflicts preserve unsaved edits. Provider suggestions are rendered as text; private image URLs are restricted to the relative image endpoint. No service worker, persistent browser cache, external font, analytics, or fixture photo is added.

The owner-run HTTPS development proxy verifies API certificates. Plain HTTP cannot submit a password. Keep .local-certs and exported development private keys private; ignore rules do not replace filesystem permissions. No TLS bypass, public hosting, certificate export/trust, browser startup, or runtime acceptance was performed by this work.

Cloud styling requires separate text consent. It sends bounded wardrobe names and controlled attributes with the occasion and manual conditions. Restrict personal details in that text when cloud styling is enabled. The server verifies candidate IDs, slots and locks before displaying a proposed combination. Images, private paths, notes and wear history remain local. Photo recognition and styling share the durable hourly invocation budget. [Stylist data handling](docs/stylist-and-outfits.md)

Cloud trip planning is off by default and has a separate host consent flag. Enabled trips reuse the same stylist provider, shared quota and call gate. Activity text, manual weather and bounded garment details may go to the provider. Trip date fields, destination, title and checklist remain local. Avoid including sensitive itinerary information in activity text when using cloud assistance. [Trip data handling](docs/trip-planning.md)

WP-09 adds an authenticated settings screen that reports effective provider modes and the host’s loaded consent flags. The profile write is CSRF-protected and versioned. Consent remains an explicit host setting for each cloud feature. Keys and model settings stay on the host.

When enabled, same-origin HTTPS serving exposes the built browser shell and selected JS, CSS and font assets. Keep the bundle directory dedicated to those public files. The document policy restricts scripts and private API requests to the same origin. Keep the API loopback-only and use the documented trusted TLS proxy if the owner opts into phone access. [Hosting boundaries](docs/windows-and-phone.md)

Host-only backup and recovery take place with the app stopped. Snapshots omit password verifiers, sessions and Data Protection keys. The database metadata and referenced images still need private storage. Restore only owner-controlled copies, verify them into a separate directory, and then reset the owner password against the restored location. [Backup and recovery](docs/backup-and-restore.md)

Runtime, Windows ACL, recovery and iPhone verification remain open. [Release readiness](docs/release-readiness.md)
