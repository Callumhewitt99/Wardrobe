# Wardrobe enhancements

## Favourites and laundry

Use **Favourite** on a garment to save or remove it, and **Favourites** in the wardrobe to filter the collection. Favourites stay attached to the garment when it is archived. Including archived pieces makes those favourites visible again.

Use **Available** to select pieces and move them to laundry, and **In laundry** to select clean pieces and mark them available. Selection applies to the current page. The server checks every item’s version and transition before saving the group. If a piece is stale, archived, unavailable or missing, the whole update is refused. Reload before selecting again. Laundry changes leave review state and wear history intact. The stylist and trip planner exclude pieces in laundry from new selections.

The P1 model adds an IsFavourite column with a false default. A fresh setup uses the P1 schema. An existing WP-09 database or backup remains compatible with WP-09. Use a data-preserving compatibility path before opening it with WP-10. Keep the existing data and backups private and intact while preparing that change. No schema upgrade was generated or applied for this package. [Backup compatibility](backup-and-restore.md)

## Wear statistics

Open **Wear statistics** in the wardrobe. Each recorded wear contributes once for each garment in its immutable wear-event snapshot. Multiple events on one date are separate logged wears. Later outfit edits leave those counts intact. Include archived pieces to see their historical statistics.

The current garment purchase price defines cost per wear. The server divides integer minor units by the number of wears and rounds half up to a minor unit. Amounts carry the garment’s recorded three-letter currency. The app shows cost per wear only when a price and at least one logged wear exist. There is no currency conversion or total across currencies. [API contract](api/README.md#wp-10-wardrobe-and-weather)

## Optional trip weather

The host defaults to manual weather. For an owner-approved non-commercial Open-Meteo lookup, review the service terms, set WARDROBE_WEATHER_MODE=openmeteo and WARDROBE_ALLOW_WEATHER_LOOKUP=true in protected host configuration, and restart. Settings shows the configured mode and active mode. Fake mode is restricted to Development and Testing and makes no external request. [Open-Meteo terms and privacy](https://open-meteo.com/en/terms)

In a saved trip, open **Trip weather** and request a forecast. Use a city name for the saved destination if more detailed text would reveal private information. The host sends that location search to Open-Meteo’s geocoder. The forecast request uses place coordinates, a time zone and the subset of trip dates inside the forecast horizon. The app maps daily temperatures to Celsius and weather codes to precipitation categories. Weather provided by Open-Meteo and location data based on GeoNames are shown with attribution. [Forecast parameters](https://open-meteo.com/en/docs) · [Geocoding and attribution](https://open-meteo.com/en/docs/geocoding-api) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)

If several places match, choose the intended location. Missing coverage, provider errors and an expired selection leave planning available with saved manual weather or unknown conditions. Choose **Use this forecast for planning** to supply it to the next generation. Manual weather takes precedence on the days it was saved. The selected forecast is temporary and tied to the exact destination, dates and owner. It does not write to the day editor’s manual fields. If cloud trip planning has also been separately enabled, applicable weather conditions may be included in a styling request. [Trip data handling](trip-planning.md)

The server keeps a bounded per-process cache of normalized lookups and weather results. The default expiration is 30 minutes, configurable from 5 to 120 minutes. Retrieval time and coverage appear with the forecast. **Refresh lookup** requests fresh data and clears the active selection until you choose it again. Open-Meteo’s service may log request metadata according to its privacy terms. The app does not use device location or send wardrobe data to the weather service. [Open-Meteo privacy](https://open-meteo.com/en/terms#privacy)

Builds, integration checks, and live provider calls are deferred. [Implementation status](IMPLEMENTATION_STATUS.md)
