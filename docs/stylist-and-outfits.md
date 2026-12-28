# WP-05 stylist, saved outfits and wear history

The stylist API generates complete combinations from the signed-in owner's wardrobe. WP-05 was accepted and committed as c08fcae. WP-06 uses the API for generation, explicit saves and wear recording. [Browser stylist handoff](browser-stylist.md)

## Candidate selection

Only Ready, Available and non-archived garments can enter a new selection. Exclusions are removed first. Each lock must identify an eligible garment in a compatible slot. A conflicting, excluded or unavailable lock returns a 422. The engine preserves a valid lock's ID and slot in every suggestion.

A complete outfit uses footwear and either a one-piece or both a base top and bottom. A top can occupy the base or midlayer slot. Outerwear, midlayers and accessories are optional. A garment can appear once per outfit and only accessory slots may repeat. Combination deduplication compares the set of garment IDs, so rearranging a result does not create another option.

Deterministic ranking considers formality, season on the owner's local calendar, supplied temperature, colour preferences and recent wear snapshots. It then uses the garment ID to break ties. Colour coordination is a soft preference. The shortlist includes locks and fills each compatible slot before adding more depth. The defaults are eight candidates per slot and sixty garments total. Local ranking reads eligible metadata and the last week of wear dates. Large inventory performance remains unmeasured.

Cold or wet conditions call for an outer layer. The rule-based path uses a compatible layer when the shortlist contains one, with medium or heavy warmth preferred for cold conditions. The response warns when an outfit lacks a suitable layer and reminds the owner to check water resistance for wet conditions. Manual weather describes supplied conditions and does not establish precise comfort or fit.

## Provider modes and privacy

- Disabled mode returns one rule-based combination where feasible.
- Fake mode is restricted to Development and Testing. It can return up to the requested count using eligible wardrobe IDs. The fake scenarios are valid, invalid-id, duplicate-slot, timeout and no-result.
- Real mode requires WARDROBE_AI_MODE=real, WARDROBE_ALLOW_CLOUD_STYLING=true, a private WARDROBE_AI_API_KEY and an owner-selected WARDROBE_STYLIST_MODEL that supports strict structured output. Cloud styling and cloud photo recognition use separate consent flags. No model is selected by default.

Enabled cloud styling sends the occasion, dress code, manual weather, requested count, locks and a bounded list of candidate IDs, display names, category, colour, formality and warmth to OpenAI. Exclusions are applied locally. Image bytes and URLs, notes, owner identity, locations from account settings, and wear history remain local. Free-text names and occasions may themselves identify a person or place. The host owner should review what is sent, possible charges and provider data controls before enabling it. The request uses store:false. Other provider retention policies still apply. [OpenAI data controls](https://developers.openai.com/api/docs/guides/your-data)

The fixed Responses endpoint receives a strict version-1 schema and has no tools. The adapter and recognition share a bounded transport. Request JSON is capped at 128 KiB, response data at 256 KiB and output at 2048 tokens. Individual calls have a thirty-second deadline within a sixty-five-second cooperative provider budget. One generation request runs at a time per process. [OpenAI Structured Outputs](https://developers.openai.com/api/docs/guides/structured-outputs)

The server validates exact schema fields, sizes, strings, enums, candidate IDs, slot compatibility, required slots, locks and duplicate combinations. It sends at most one corrective request with a safe validation code. Refusals, timeouts and unavailable providers go directly to fallback. Generation filters outdated proposals against a fresh owner-scoped garment read before returning them. It reports a conflict if wardrobe changes invalidate every proposal. Model titles and explanations are untrusted display text. API warnings come from the server.

Cloud attempts, including repairs, reserve a rolling hourly slot in the same ProviderCalls budget as recognition. Failed and unknown attempts count conservatively. If quota or reservation storage is unavailable, generation can still use the rule-based result. Audit data contains the provider/model, timestamps, duration, token counts when available and transport outcome. Existing thirty-day cleanup covers both features. The budget limits invocations and provider billing controls govern spending.

## Persistence and wear snapshots

Save and replacement selection check owner, eligibility, complete slot coverage and duplicates inside the SQLite write transaction. Patch and delete require the current outfit version. Metadata-only edits and saved reads work when a previously selected garment is archived, unavailable or has changed category. The response displays eligibility or slot warnings. A replacement selection must meet current rules.

Wear logging accepts a calendar date and either an owned outfit ID or explicit owned garment IDs. It copies those IDs into WearEventItems in the same transaction as the event. History allows owned archived garments to represent past wear. Changing an outfit updates only its current selection. Deleting an outfit clears the optional link on its wear events and preserves their item snapshots.

The existing outfit and wear tables support these operations. The provider audit model makes ProviderCalls.JobId optional for request-based styling and retains the same-owner job link for recognition. An existing database may need a separate data-preserving schema update before cloud styling can record reservations. Older model integration remains covered by the schema notes. [Persistence model](schema.md)

## Verification remaining

The owner requested no builds or tests. API compilation, generated OpenAPI, SQLite transactions, fake and rule-based behavior, concurrency, and runtime integration remain unverified. A live smoke check requires a selected compatible model and the owner's separate consent. No provider was enabled or called during implementation. [Implementation status](IMPLEMENTATION_STATUS.md)
