# ADR 0010 — Stylist browser flow and saved looks

Date: 2026-12-28
Status: Accepted by owner. Browser and runtime verification remain deferred.

WP-06 starts from accepted WP-05 commit c08fcae on wp-06-stylist-frontend. Use the existing Angular session guard, CSRF flow, private image component and server contracts.

Keep the editable brief, locks and exclusions in route-local state. Keep each result's submitted brief with its options so later edits cannot change the metadata saved with an earlier result. Render the source and warnings returned by the server. Reuse the eligible wardrobe query for the lock picker. Compatibility and availability remain server decisions.

Use an explicit, cancellable generation request and a separate save. Retain a previous result when generation fails or is cancelled. Require regeneration before saving an option that conflicts with the current locks or exclusions.

Give saved looks a paginated list and direct detail routes. Use versioned commands for name and notes changes and confirmed removal. Keep dirty fields on conflicts. Record dates as calendar strings and default to the owner's today. Refresh recent wear after recording so it reflects server snapshots.

The owner's build and runtime checks remain deferred. WP-07 starts after WP-06 acceptance.
