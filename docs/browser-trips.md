# WP-08 browser trips and packing

The Trips section uses the accepted trip API over the same authenticated HTTPS origin as the wardrobe. Open /trips to browse, /trips/new to create, or /trips/:id for an itinerary and its packing checklist.

## Set up a trip

Enter a name, destination and date range of one to fourteen inclusive days. A time zone is optional. Date inputs are submitted as calendar strings. Date labels use UTC formatting for the calendar fields so a display time zone cannot shift them to a different day.

Use Trip details to change dates and packing preferences. Changing a range keeps overlapping days. When a change would remove days that have planned outfits, the browser shows the affected dates from the server and asks for explicit confirmation. Confirming uses the exact submitted date change and its original version. Editing the form again clears that confirmation.

## Plan the itinerary

Choose a date to edit the daytime activity, dress code, manual low and high temperatures, or precipitation. Add an evening activity for a second outfit and optionally give it a separate dress code. Save the day before generating. The itinerary displays the server's outfit coverage, source and weather warnings, with private wardrobe images and links to each garment.

Generate outfits explicitly. Replacing an existing plan asks for confirmation and keeps the currently visible plan until the server returns the updated trip. The browser shows indeterminate progress. Stop waiting aborts the browser request and prompts a reload, because the server may already have committed the plan. A stale version or an uncertain write also prompts a reload. Draft fields remain visible until the owner agrees to discard them or a save succeeds.

Manual weather remains the only weather input. Local planning works with cloud assistance disabled. If the host enables optional cloud trip planning, provider consent and request data follow the existing backend contract. [Trip planning and privacy](trip-planning.md)

## Pack

The checklist groups planned wardrobe garments and manual extras. It shows each planned garment once and lists all dates when an outfit uses it. A packing checkbox sends the currently displayed trip version. The checkmark updates from the returned trip and the status banner reports the saved change. Reloading reads the saved server flags.

Add manual extras by label and quantity, or edit and remove an existing extra. The browser preserves an open extra draft when a different checkbox saves. Regeneration keeps manual extras and checked flags for garments retained by the server. New generated entries start unchecked. Removing a trip requires confirmation and keeps wardrobe items and saved looks.

## Verification remaining

The owner excluded builds and tests. Browser verification remains open for trip creation, itinerary editing, date-removal confirmation, generation and reload, retained packing flags, manual extras, stale recovery, keyboard interaction and narrow viewports. No application startup, cloud call or fixture ran during this work. [Implementation status](IMPLEMENTATION_STATUS.md)
