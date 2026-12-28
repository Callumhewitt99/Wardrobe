# ADR 0008: WP-04 browser wardrobe, private queues, and HTTPS development

Date: 2026-12-28
Status: Accepted by owner. Runtime verification remains deferred.

The owner accepted WP-03, requested its commit and a new WP-04 branch, and excluded builds/tests. Committed WP-03 as 265c6fe and created wp-04-wardrobe-frontend. Migrations remain excluded. Do not start WP-05 or infer runtime acceptance from source checks.

Keep strict standalone Angular and existing pinned dependencies. Application services/authoritative rules remain server-side. Define typed client DTOs and a focused HttpClient boundary; use native semantic forms with presence-aware diffs rather than adding a forms/UI dependency. Prices use currency-aware integer parsing and reject unsafe browser precision. Later outfit/trip/settings routes stay unavailable.

Preserve Threadkeep's warm paper/charcoal/green identity and local serif/body fonts. One responsive navigation switches between sidebar and mobile bottom bar. Use real authorized inventory only, Original fallback, explicit empty/error/loading states, labelled inputs, native progress/disclosures, visible focus, and reduced-motion support. No external fonts/assets, fixture wardrobe, image generator, analytics, or public bind.

Use server cookies, a route guard, explicit session-bound CSRF bootstrap/refresh, safe return paths, and a session revision fence. Only a pre-action csrf_invalid response permits one automatic replay; mutations otherwise require explicit retry. No credentials, file bytes, tokens, or personal metadata in persistent browser stores or logs.

Keep the upload queue in a root-scoped memory service so navigation does not lose keys. Bound it to twenty entries/150 MiB retained bytes and one network upload at a time. Freeze UUID key/photo/name on first attempt, keep them on ambiguous failure/cancel, and release file bytes on confirmed success. A reload/sign-out loses the queue; document server reconciliation rather than claiming durable browser recovery. Angular XHR is selected for upload progress; the client remains browser-only, without SSR or a service worker.

Keep saved detail and dirty form baselines separate. Poll lightweight jobs while visible, refresh detail on status change, cancel stale reads before commands, and stop after terminal/error/navigation. Suggestions remain visibly separate; approval sends only deliberate owner corrections and the expected version. Preserve unsaved input after a conflict; only an explicit reload resets it. Archive/restore requires a clean form.

Add an owner-run HTTPS dev profile and a verifying HTTPS API proxy. Certificates remain private, local, ignored, and owner-managed; no export/trust/start occurs in this session. Plain HTTP cannot submit a password. The https-fake API profile selects deterministic adapters without cloud calls. Production/phone hosting and consent/settings remain WP-09.

No builds, tests, migrations, browser sessions, runtime data, certificates, provider calls, or deployment were executed/created. Lint/format/source checks do not establish compilation, accessibility, browser behavior, or live acceptance. See [browser handoff](../browser-wardrobe.md) for precise behavior and remaining owner gates.
