# ADR 0009 — Outfit generation, persistence and wear history

Date: 2026-12-28
Status: Accepted by owner. Runtime verification remains deferred.

WP-05 starts from accepted WP-04 commit 810d935 on wp-05-stylist-engine. The backend exposes generation, saved outfits and wear snapshots for the later browser workflow.

Keep pure ranking, slot compatibility and structured validation in Application. Infrastructure loads owner-scoped inventory, rechecks eligibility and handles SQLite writes and provider calls. Use deterministic ranking and the owner's existing garment data for both the rule-based and development fake modes. Use eligible inventory and slot coverage to establish feasibility before a cloud call.

Use the existing Responses API configuration conventions. Enable text styling independently from photo recognition through the host's cloud-styling flag. Give each proposal one corrective attempt at most and return the local combination when the provider fails. Share the hourly usage budget with recognition. A cloud styling reservation has no job ID, while recognition records retain their job links.

Generation returns hydrated suggestions for explicit save. The write transaction validates current eligibility. Outfit version checks protect edits and removal. WearEventItems link to the garments worn on the event date, so outfit edits and removal preserve wear history.

Builds, tests, live provider calls and database upgrades are outside this implementation turn. Real model compatibility and runtime acceptance remain pending.
