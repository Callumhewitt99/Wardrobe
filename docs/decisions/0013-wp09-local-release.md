# ADR 0013 — Local release and recovery

Status: Accepted by owner

Date: 2026-12-28

Threadkeep keeps the API loopback-only. An explicitly configured directory may serve the built Angular shell and named JS, CSS and font assets over HTTPS on the same origin. The browser bundle’s CSP limits scripts, images and API calls to that origin. Phone access is an optional owner-configured TLS reverse proxy on the private network. [Deployment](../deployment.md)

The offline data command serializes against current app instances and owner maintenance using the data root’s file lock. Backups pair a SQLite snapshot with only the referenced image objects. Owner password verifiers and sessions are cleared and SQLite compacts the copy. Key rings are excluded. Restore checks exact schema identity and file integrity and publishes a new private root, after which the owner explicitly switches and resets the password. Existing database upgrades remain separate. [Recovery procedure](../backup-and-restore.md)

The authenticated settings screen updates existing owner preferences with CSRF and optimistic concurrency. Cloud features continue to require independent consent in protected host configuration. The browser shows loaded flags, effective modes and data-sharing guidance. Provider keys and model settings remain on the host. The display reflects configuration readiness.

The owner excluded builds, tests and test scripts. The release still needs device and recovery verification plus a true background-removal derivative for WR-04. [Release readiness](../release-readiness.md)
