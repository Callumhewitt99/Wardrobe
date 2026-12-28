# ADR 0012 — Trip browser workflow and versioned checklist

Date: 2026-12-28
Status: Accepted by owner. Runtime verification remains deferred.

WP-08 starts from accepted WP-07 commit 667bee7 on wp-08-trip-frontend. Reuse Angular's owner guard, CSRF client boundary and the existing outfit board for itinerary garments.

Use calendar strings and UTC formatting for date-only display. Organize a trip into itinerary, packing and trip details. Edit one date at a time, and use the server's affected date list to confirm removal of planned dates. Retain dirty form input on failure and require an explicit reload after an ambiguous write or stale version.

Each trip mutation uses the most recently returned trip version. Serialize writes within the screen, and update checklist state from successful responses. Regeneration asks for confirmation and retains the previous displayed plan while waiting. Stopping the wait triggers a reload before another write because a server commit may already have occurred.

Build, tests and browser acceptance remain deferred. WP-09 starts after owner acceptance.
