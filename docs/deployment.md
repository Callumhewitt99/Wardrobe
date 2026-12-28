# Local hosting and private owner setup

WP-00 through WP-10 are accepted. The release record retains deferred target Windows and iPhone verification. WP-11 starts with browser installation on the published HTTPS origin. [Implementation status](IMPLEMENTATION_STATUS.md)

## Run locally

Follow the README for owner-run compilation, owner setup, and trusted HTTPS startup. WP-09 also supports serving the built browser bundle under the API’s HTTPS origin. Set WARDROBE_BROWSER_ROOT only to the bundle’s public browser directory. Keep WARDROBE_DATA_ROOT outside that directory and any other web root. [README](../README.md) · [Windows and iPhone hosting](windows-and-phone.md)

The https launch profile uses https://localhost:7080 and HTTP health on 5080. The https-fake profile uses the same addresses with deterministic adapters. The local and fake profiles use anonymous HTTP endpoints where password sign-in is unavailable. The Angular HTTPS development profile on localhost:4200 uses a certificate-verifying API proxy. Its exported development private key is sensitive and belongs in a private .local-certs directory. [Browser wardrobe development](browser-wardrobe.md)

Kestrel accepts loopback endpoints only. Phone access requires a separate trusted HTTPS proxy and narrow firewall rules after the owner opts in. Keep credentials and private keys outside the repository and send passwords only over verified HTTPS. [Phone setup and checklist](windows-and-phone.md)

Publish the complete Angular browser output to include the installation manifest and icons. Supported browsers can install Threadkeep from that HTTPS origin. [Installation guide](install-web-app.md)

## Protect and recover private data

Run owner commands and the API as the same OS account. The data root must be a dedicated directory outside the served roots. First use needs an absent or empty directory. The app creates a .threadkeep-data marker, with owner-only Windows ACLs or Unix 0700 directories and 0600 managed files. Managed contents include wardrobe.db, keys/, objects/, staging/, and the operation lock. The app rejects links and reparse points, and Windows Data Protection uses current-user DPAPI. The account and host administrators remain trusted.

Only the interactive owner setup initializes a fresh schema and creates the owner. It refuses to replace an existing owner. Password reset uses masked console input, rotates the security stamp, and revokes sessions. Both commands are local. Existing older schemas require a separate data-preserving compatibility process.

Stop the app and other writers before backing up or restoring. Backup creates a SQLite and referenced-image snapshot in a new private location. Restore verifies the schema and images into a separate fresh data root. Once you select the restored root, run the local password reset before restarting. [Backup and recovery commands](backup-and-restore.md)

## Provider consent

Default settings disable recognition, styling and background removal. Trips default to local rules with manual weather. Settings shows the active modes and the host’s independent photo, styling, trip and weather consent flags. Change consent and provider values through protected host configuration and restart. Keep provider secrets out of browser settings and request logs. [Optional forecast configuration](wardrobe-enhancements.md#optional-trip-weather) · [Local background removal](background-removal.md)

Read each disclosure before opting in. Photo recognition can send sanitized garment pixels to OpenAI. Styling and trip planning can send bounded structured text. Provider charges and retention may apply, and the shared hourly request limit is separate from provider billing controls. [Photo recognition privacy](recognition-and-review.md) · [Stylist privacy](stylist-and-outfits.md) · [Trip privacy](trip-planning.md)

Use the pinned native image dependencies on the target host and keep upload, decoded pixel and concurrency limits in place. Only the authenticated image API serves private objects. [Uploads and jobs](uploads-and-jobs.md)
