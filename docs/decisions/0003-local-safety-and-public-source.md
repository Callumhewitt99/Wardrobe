# ADR 0003: Public source, private runtime

Date: 2026-12-27
Status: Accepted for WP-00

The owner confirmed that this repository will be public. Documentation must use relative paths and placeholders, and must not include personal host paths or data. Preserve the full supplied build specification unchanged. No license is assumed or added on the owner's behalf.

Default runtime binding is loopback only. WP-00 rejects public URLs, custom Kestrel endpoint sections, and LAN enablement until owner authentication and trusted HTTPS are available. HTTP is sufficient for the anonymous local health preview. Future authentication requires HTTPS: session/anti-forgery cookies already default to Secure, HttpOnly, and SameSite Strict. The auth fallback policy fails closed for future endpoints; only liveness and development OpenAPI are anonymous. No login, credential setup, CSRF token issuance, or session lifecycle is claimed complete.

Map the specified WARDROBE_* variables explicitly into immutable configuration. AI/background defaults are disabled; weather defaults to manual. Explicit fake selections are accepted only in Development/Testing and currently select modes, not working feature adapters. Real integrations are unsupported and rejected. DATA_ROOT is validated outside both wwwroot and any configured web root, resolved relative to the API content root, and is neither created nor served by WP-00.

Track exact package locks and pin CI actions by immutable commit. Use checksum-verified Gitleaks 8.30.0 for a read-only CI scan. Ignore local runtime data, credential files, dependency caches, and IDE artifacts. Secret scanning reduces accidental publication risk but cannot prove absence of sensitive data or grant redistribution rights.
