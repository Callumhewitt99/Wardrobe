# API baseline — WP-00

The only implemented application endpoint is:

| Method | Path | Authentication | Response |
|---|---|---|---|
| GET | /api/v1/health | Anonymous | 200, application/json, {"status":"ok"}, no-store |

This is process liveness only. It does not assert database, storage, provider, owner, or authentication readiness. Development also exposes generated OpenAPI at /openapi/v1.json. That discovery endpoint is disabled outside Development.

A .NET build uses Microsoft.Extensions.ApiDescription.Server to generate **wardrobe-v1.json in this directory**, from controller metadata. It has not been generated in this session because builds are reserved for the owner. CI requires the generated file before uploading the OpenAPI artifact. After the owner's first successful build, review and commit it. Do not generate a fictional contract from the product roadmap.

API conventions:

- /api/v1 base path; camelCase property names; canonical string enum values (numeric enum inputs rejected); unexpected JSON members rejected.
- Opaque UUID IDs; UTC ISO 8601 instants; DateOnly ISO calendar dates; application-managed positive numeric versions.
- PagedResponse<T> contains items, page, pageSize, and totalCount. Future query validation must default to 24, cap at 100, and sort stably by CreatedUtc then Id descending.
- ExpectedVersionRequest establishes a positive expectedVersion field. Actual conflict checking and 409 handling belong to WP-01 and subsequent aggregates.
- ProblemDetails and ValidationProblemDetails contain a stable code, safe detail, and traceId. Validation errors do not echo submitted values. Exception messages and raw provider payloads are not returned.
- Status-only and exception responses use application/problem+json even for browser Accept headers. Error responses use no-store; 405 has the stable method_not_allowed code. The health client validates the runtime response shape instead of trusting a TypeScript cast.
- All future routes require authentication by default. All unsafe controller requests have anti-forgery validation by default. No application mutations or auth routes are implemented yet.

See the [normative contract](../../WARDROBE_BUILD_SPEC.md#6-http-api-contract) for future endpoints. The Angular HealthResponse currently mirrors the single health DTO; generated TypeScript contracts can replace this once the OpenAPI artifact is available.
