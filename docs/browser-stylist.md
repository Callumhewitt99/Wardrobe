# WP-06 browser stylist and saved looks

WP-06 was accepted and committed as 1fa74ec. The stylist and saved looks use the owner-authenticated WP-05 API on the same trusted HTTPS origin as the wardrobe. Owner-run setup appears in the [README](../README.md).

## Style and regenerate

Open /stylist. Enter an occasion, choose one to three options, and optionally enter a dress code, temperature in Celsius and precipitation. The provider mode is controlled by the host. When cloud styling is enabled, the brief and bounded candidate metadata go to the configured provider. [Provider configuration and privacy](stylist-and-outfits.md)

Choose an outfit slot and find a ready, available piece to lock before generating. You can also lock pieces on a result board. Locks retain both garment ID and slot. Unlock an occupied non-accessory slot before choosing another garment for it. Use Exclude to skip an unlocked garment when regenerating. Remove an exclusion to allow that piece again.

The browser requests complete outfit options. It displays the server's rule-based, development fake or AI attribution, and its warnings about layering or missing options. Images come from the owner's authorized wardrobe. If a photo fails, the existing image component can try the Original and shows a text fallback. A structured infeasibility response explains the required categories. Repeated generations can return the same eligible combination, particularly in rule-based mode.

Generation shows indeterminate progress. Cancel stops the browser request and keeps previous options. Any provider work already performed can still count toward the host's allowance. Leaving the page disposes of the request and local drafts. Generation and save are independent.

## Save and record wear

Select an option, supply a name and optional notes, and save explicitly. The browser sends garment IDs, slots and lock flags with the occasion and weather from that generated result. If current locks or exclusions conflict with the visible option, regenerate before saving. A new availability conflict keeps the visible option and displays recovery guidance. After an ambiguous save, check Saved looks before retrying.

Open /outfits to browse saved looks or /outfits/:id for a look's current pieces, warnings, name, notes and recent wear. Save changes or remove the look using its current version. Name and notes stay in the form on a version conflict until you choose to discard edits and reload. Removal asks for confirmation and preserves the original wear snapshots.

Mark as worn records a calendar date and optional notes against the outfit's saved selection at the time of the server write. The default day uses the owner's configured time zone. Recent wear displays up to five saved entries and the total count. After an ambiguous wear response, check recent history before retrying.

## Verification remaining

The owner excluded builds and tests. Angular lint and formatting, source inspection and a redacted secret scan were used for verification. Strict-template compilation, actual keyboard and viewport behavior, private image loading, generation and cancellation, save conflicts, wear dates, and deletion behavior still need runtime verification. No cloud provider calls ran during this work. [Implementation status](IMPLEMENTATION_STATUS.md)
