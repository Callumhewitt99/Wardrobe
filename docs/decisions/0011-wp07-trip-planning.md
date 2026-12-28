# ADR 0011 — Versioned trip plans and packing reconciliation

Date: 2026-12-28
Status: Accepted by owner. Runtime verification remains deferred.

WP-07 starts from accepted WP-06 commit 1fa74ec on wp-07-trip-planner.

Store dates as DateOnly. Manage day creation and removal through the trip range, with explicit confirmation before deleting dates that have saved outfits. Preserve overlapping dates and track whether changed planning inputs need regeneration.

Use the existing trip tables and JSON fields. Give the trip aggregate one version across metadata, day inputs, generation, packing edits and deletion. Keep provider work outside the write transaction. Validate coverage and current eligible garments, then replace outfits and reconcile packing rows in one transaction. Keep retained generated row IDs and packed flags. Manual extras are independent.

Reuse the existing outfit slot rules, candidate ranking and stylist provider. Prefer compatible repeated layers, bottoms and shoes locally. Enforce the no-reuse preference and treat the distinct target as soft. For provider-assisted planning, cap the trip at four calls under the existing usage and concurrency gates. Use local selection when the provider is disabled, unavailable or returns an unusable proposal. Real trip assistance requires separate host consent because an activity brief can include travel details.

WP-07 adds backend contracts. Builds, tests, data changes and runtime checks remain deferred. WP-08 owns the trip and packing browser flow.
