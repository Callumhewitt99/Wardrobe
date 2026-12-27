# API contract — WP-01

Base path: /api/v1. Controllers provide the source for generated OpenAPI; no handwritten document is presented as generated output.

| Method | Path | Access | Response |
|---|---|---|---|
| GET | /health | Anonymous, loopback HTTP/HTTPS | 200 {"status":"ok"}, no-store; process liveness only. |
| GET | /auth/csrf | Anonymous, HTTPS | 200 {requestToken, headerName}; antiforgery and XSRF cookies; no-store. |
| POST | /auth/login | Anonymous, HTTPS + CSRF | JSON {password}; 200 OwnerSummary plus secure session cookie; generic 401 invalid_login; 429 rate_limited; 503 owner_setup_required when the database is absent. |
| POST | /auth/logout | Authenticated, HTTPS + CSRF | 204; revoke current server session and expire session/CSRF cookies. |
| GET | /auth/me | Authenticated, HTTPS | 200 OwnerSummary; 401 without a valid session. |

OwnerSummary contains id, displayName, timeZoneId, currencyCode only. It never contains password hashes, security stamps, session IDs, keys, filesystem paths, or provider settings.

Authentication is unavailable over plain HTTP; anonymous auth calls return 403/https_required. Signed-out protected calls may be rejected with 401 before the transport filter. The anonymous health endpoint remains usable over HTTP. There is no public owner setup, signup, password-reset, user-ID lookup, or metadata mutation endpoint.

## CSRF lifecycle

1. On a trusted HTTPS origin, GET /api/v1/auth/csrf and retain the cookies.
2. Supply the returned requestToken in X-XSRF-TOKEN on login and all other unsafe calls. Angular can read the Secure, SameSite Strict XSRF-TOKEN cookie; the server's __Host-Wardrobe.Antiforgery cookie is HttpOnly.
3. Login sets __Host-Wardrobe.Session and expires both CSRF cookies. The response includes X-CSRF-Refresh: required. Make a new GET /auth/csrf after applying these cookies, before the next mutation.
4. Logout requires the signed-in token, removes the database session, and clears authentication/CSRF cookies. Fetch /auth/csrf again for the anonymous login state.

Tokens are tied to the active session ID as well as the framework's identity binding. Tokens from another/previous authenticated session are rejected. CSRF failures return 403/csrf_invalid with a safe retry message; anonymous retrieval does not bypass mutation checks. Do not persist auth tokens in localStorage.

Login accepts only application/json, at most 2 KiB, with a password of 1–128 characters for verification. Host setup accepts 12–128 characters. Missing/invalid input returns safe validation errors without echoing supplied credentials. The process-wide fixed-window budget defaults to five attempts per sixty seconds; it counts all login attempts and returns 429 plus Retry-After when available. There is no queue.

## Shared conventions

- camelCase JSON; canonical string enums with numeric inputs rejected; unexpected JSON members rejected.
- Opaque UUID IDs, UTC ISO 8601 instants, ISO calendar dates, positive application-managed versions.
- PagedResponse<T> establishes items/page/pageSize/totalCount for later resources (default 24, maximum 100, stable CreatedUtc + Id descending ordering).
- ConcurrencyConflictException.RequireVersion and EF concurrency tokens establish stale-write handling. 409/stale_version includes currentVersion when known from an authorized read.
- ProblemDetails/ValidationProblemDetails include code, safe detail, traceId and no-store. Status-only and handled exception errors use application/problem+json, including for browser Accept headers.
- All future application routes require authentication by default; all unsafe controllers validate CSRF. Owner scoping is server-derived, never accepted from the client.

In Development, /openapi/v1.json exposes generated controller metadata. A .NET build emits docs/api/wardrobe-v1.json via Microsoft.Extensions.ApiDescription.Server. The owner has requested no builds, so the WP-01 artifact has not been generated or verified. Review and commit it after the owner's build. Runtime contract generation must not initialize storage, the owner, or SQLite.

No clothes/image/outfit/trip endpoints are implemented yet. Their normative future contracts remain in the unchanged specification.
