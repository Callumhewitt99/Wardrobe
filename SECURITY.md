# Security

Threadkeep is an unfinished local application. WP-01 provides owner/authentication code and WP-02 adds private uploads and durable image jobs; runtime/security acceptance has not been performed. Do not expose the preview publicly or treat it as a production-ready store for personal photos.

A public source repository is separate from a publicly accessible application. Keep credentials, photos, databases, locations, logs, backups, Data Protection keys, and generated personal imagery out of Git. Ignore rules and secret scans are conveniences, not proof that data is safe to publish. Review staged changes.

Create/reset the single owner only through the interactive host console command, under the API's OS account. There are no public signup/reset endpoints or default credentials. Authentication requires trusted HTTPS, server-validated revocable sessions, Secure/HttpOnly/SameSite Strict cookies, CSRF tokens, and a process-local login rate limit. Do not disable certificate validation, forward credentials over HTTP, or manually weaken DATA_ROOT permissions.

Report a suspected vulnerability through the repository's private vulnerability reporting feature if the owner enables it. Do not publish credentials, personal data, or private deployment addresses in issues. Revoke leaked credentials immediately; removing them from the latest commit does not remove them from history.

No paid provider adapter, analytics, external identity provider, public bind, migration, or automatic schema upgrade is configured. Deployment defaults remain disabled AI/background processing and manual weather. CI has read-only repository permissions and receives no provider credentials.

Uploaded filenames and MIME headers do not control paths or decoding. Original/thumbnail PNGs are encoded from pixels, with raw uploads limited to private staging and deleted on completion. Native limits, permissions, metadata removal, and job-recovery behavior remain unverified. Background removal is unavailable and is never represented by a crop/resize. Private objects/staging/key-ring layouts are ignored even under custom data folders; review all staged files because ignore rules are not proof against disclosure.
