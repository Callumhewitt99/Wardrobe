# ADR 0004: Validate listener addresses and preserve the API error contract

Date: 2026-12-27
Status: Implemented; runtime verification pending the owner's build

Validate listener URLs before registering them. WP-00 accepts only loopback HTTP/HTTPS URLs with distinct, nonzero ports. Reject empty entries, credentials, paths, queries, fragments, and custom Kestrel endpoint sections instead of silently discarding unsupported URL components. ListenLocalhost owns both loopback interfaces, so two entries on the same port would conflict even if their host spelling differs.

Check DATA_ROOT against both the conventional wwwroot and the actual configured web root. Compare paths using the host platform's case rules. This is lexical configuration validation; filesystem permissions, junction/symlink handling, and safe object-key storage belong to the file-store package.

Use a single safe ProblemDetails writer for status-only errors and handled exceptions. A browser Accept header must not prevent a JSON error body. Use no-store, stable codes, trace IDs, and safe messages; never include exception text or submitted values. Preserve explicitly supplied machine codes for future domain errors.

Treat the health response as unknown JSON until its exact status-only shape is checked. An unexpected response must show the existing unavailable/retry state, without reflecting server data into the UI.

The owner excluded tests and reserved builds for themselves. Lint, formatting, source inspection, public-source secret scanning, and installed reference API checks provide limited verification only; they do not establish runtime acceptance.
