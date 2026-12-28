# ADR 0014 — Wardrobe usage and optional forecasts

Status: Accepted by owner

Date: 2026-12-28

Favourites belong to the garment, including archived garments. Persist IsFavourite with a false default and a versioned write independent of its review state. Laundry uses bounded atomic batches over the existing availability states and versions. Existing selection rules continue to enforce availability. No new laundry state is needed.

Wear counts query immutable wear-event item snapshots. Cost per wear uses the current garment price divided by its count and rounds half up to the nearest minor unit. The endpoint serializes minor-unit amounts as decimal integer strings to preserve SQLite integer precision in browsers. Each record carries its own currency and has an unavailable cost per wear when no price or logged wear exists.

Open-Meteo is a host opt-in with a separate development fake. An explicit weather lookup resolves ambiguous destinations through owner selection. It requests only the forecast date overlap and validates returned fields. The app caches results in bounded memory and can refresh on demand. It accepts a selected cached context only for the matching owner, destination and range, and uses it where manual weather is missing. Generation can continue if the forecast is unavailable and never initiates an external weather request itself. [Weather and privacy](../wardrobe-enhancements.md#optional-trip-weather)

The model adds one persisted field and WP-09’s backup schema validation still requires an exact match. Older data and backups need a compatible release or separate data-preserving compatibility work. The owner excluded builds and tests from this session. [Implementation status](../IMPLEMENTATION_STATUS.md)
