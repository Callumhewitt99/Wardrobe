# WP-07 trip planning and packing

WP-07 was accepted and committed as 667bee7. Create a trip with a title, typed destination and inclusive calendar dates. Each trip has one to fourteen dates. Date handling uses DateOnly throughout, including across time zone and daylight saving changes. An optional time zone is stored as a supported host ID. [Browser trips workflow](browser-trips.md)

## Dates, activities and weather

Creating a trip creates one day row per date. Patch the trip to edit metadata, replace the planning inputs for named dates, or change the range. A row in days replaces that date's activity, dress code, weather and evening inputs. Omitted dates keep their inputs. The primary outfit covers the day. An evening activity requests a second outfit, with its own optional dress code.

Weather is manual by default. Optional lowC and highC must be between -60 and 60 and ordered when both are provided. Precipitation supports Unknown, None, Rain, Snow and Mixed. Daytime ranking prefers the high and evening ranking prefers the low. If the owner selects a fresh WP-10 forecast, it applies only to covered days without saved manual weather. Trip laundry access remains an informational preference. [Optional weather](wardrobe-enhancements.md#optional-trip-weather)

Range edits retain the IDs, activities and outfits of overlapping dates. New dates begin empty. Removing a date with saved outfits returns a conflict and the affected dates until the owner explicitly confirms. Confirmed removal prunes generated checklist rows that no retained outfit uses. Manual entries and packed flags for retained garments survive. Changing the dates or planning inputs marks the saved plan for regeneration and leaves the retained selections visible.

Every trip, plan and checklist mutation after creation uses expectedVersion. A stale 409 returns the current version if available. Reload before resubmitting. WP-08 uses this contract for the browser editing and confirmation flows.

## Complete plans and reuse

Generation starts with an owner-scoped snapshot of ready, available, non-archived garments and the trip's current version. Each date has a complete set of requested slots. The local algorithm ranks candidates by the existing stylist rules and gives compatible bottoms, shoes and layers extra weight once selected. It favors rotating tops and one-pieces, while still using the owner's dress code and supplied conditions. A distinct count target is soft and an overrun appears in the plan warnings.

Turning off reuse makes each selected garment unique across the trip. The planner checks whether the available footwear and combinations of one-pieces or top/bottom pairs can cover every outfit. A provider option that would exhaust a required category for later outfits is replaced by local planning. A plan that repeats compatible outfits reports the repetition. When no complete option fits, a 422 identifies the affected dates and the previous plan stays saved.

Local planning works with disabled AI. Fake mode can exercise the existing fake stylist adapter. When the host has valid real styling configuration and separately enables WARDROBE_ALLOW_CLOUD_TRIP_PLANNING, the planner may use the same stylist provider. It sends the activity text, dress code, manual conditions, bounded candidate metadata and compatible IDs already in the capsule. Trip title, destination, actual calendar dates, photos, packing labels, and wear history stay local. Activity text and garment names may still include personal details. [Stylist provider settings and data handling](stylist-and-outfits.md)

A trip generation uses at most four provider invocations, shared with the existing hourly quota and concurrency gate. Later slots use local selection. Provider failures or invalid proposals switch subsequent slots to local planning. The overall planning deadline is 115 seconds and the existing provider limit is 30 seconds per attempt. If the cooperative deadline interrupts work before commit, the previous plan stays saved. The final plan stores local and provider outfit counts, provider source if used, and safe warnings.

## Atomic regeneration and checklist

The server proposes a full plan before opening the write transaction. The typed validator requires each scheduled day and evening slot exactly once and checks garment ownership, availability, outfit coverage and compatible slots. At commit the server rechecks the trip version and the selected garments' current eligibility. Any failed check or uncommitted write leaves the prior plan and checklist in place.

One generated checklist row represents one owned garment, regardless of how often it is used. The response derives sorted unique use dates from persisted outfit selections. Regeneration preserves retained row IDs and packed flags, adds missing garments as unpacked and removes rows for garments absent from the new plan. Manual extras stay independent, with quantities from 1 to 9999. Generated entries can only change their packed flag. An outfit plan retains existing clothing if later archived or made unavailable and shows a warning on read.

The trip, day, outfit and packing mappings were already present. Planning preferences, per-date dress and evening inputs, and plan summary use the existing PreferencesJson column. TripDay retains activity notes and manual weather. No schema changes were needed for WP-07. Earlier schema compatibility requirements still apply.

## Verification remaining

The owner excluded builds and tests. Compile, generated OpenAPI, SQLite rollback and version behavior, a multi-day runtime plan and browser acceptance remain unverified. No provider or fixture ran. WP-08 supplies the trip browser source. [Implementation status](IMPLEMENTATION_STATUS.md)
