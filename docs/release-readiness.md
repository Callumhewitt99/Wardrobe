# Release readiness

The owner accepted WP-09 and the WR-04 local background removal implementation. Target Windows PC and iPhone release evidence remains pending. [Implementation status](IMPLEMENTATION_STATUS.md)

## Dependency review

On 2026-12-28, npm’s advisory registry reported zero known advisories for the Angular lockfile. NuGet’s configured source reported no vulnerable entries across the four restored .NET projects, including their transitive dependencies. The NuGet command used the existing resolved assets and did not restore. These are advisory lookups for the resolved dependency sets. Host OS, .NET runtime, proxy and bundled native components still need their applicable vendor updates. [npm audit](https://docs.npmjs.com/cli/audit.html/) · [NuGet auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)

```powershell
npm --prefix src/wardrobe-web audit --package-lock-only --ignore-scripts
dotnet package list --project Wardrobe.sln --no-restore --include-transitive --vulnerable --config NuGet.Config
```

CI now reports .NET advisories after its locked restore and gates the npm job on high/critical advisories. The existing lint, format, build, and secret checks remain in the workflow. The workflow was not triggered for WP-09. All cloud opt-ins are explicitly false in CI. [CI workflow](../.github/workflows/ci.yml)

## Owner acceptance

- Use a fresh private data root, a current API and browser bundle, and the same OS identity for app and maintenance. Confirm trusted HTTPS, owner setup, signed-out access boundaries, anti-forgery rejection, upload limits and stored image privacy. Review all P0 checks and the required scenarios T01–T14 and T16–T22. Use the local fake mode where supported. Only a future approved real-provider review can establish live model operation. [Specification](../WARDROBE_BUILD_SPEC.md#12-definition-of-a-minimum-viable-release)
- With synthetic garments, exercise intake and manual approval, outfit locks and wear history, multi-day trips and checklist persistence, provider-disabled and offline fallback, and restart. In Settings, save preferences, reload and check persisted values. Check a stale settings save preserves the edits. Compare provider and consent labels against the actual host’s disabled and fake configurations. Nothing needs a live cloud call to prove these local paths.
- Rehearse backup and recovery into a new root. Confirm refusal for an existing destination and a damaged or incompatible snapshot. Switch only after reviewing the new root, reset its owner password, and compare originals, thumbnails, outfit history, trip plan and packed flags before accepting. [Backup procedure](backup-and-restore.md)
- Verify trusted same-origin HTTPS and safe file capture and gallery uploads on the target iPhone. [Windows and iPhone checklist](windows-and-phone.md)

## Performance workload

The release verification fixture seeds 300 synthetic Ready garments across the main categories and generates a JPEG around 5 MiB. It records catalogue, upload, outfit and trip timing on the host. Synthetic records and images are discarded with the fixture directory. [Runnable fixture](release-verification-suite.md#performance-workload)

On the target PC record hardware, OS, release and configuration, dataset size, timing sample count, warm/cold conditions, and p50/p95. Target first-page catalog API p95 under 500 ms, excluding image decode. Check that the 5 MiB upload returns after persistence and queueing while processing continues separately. Observe memory and browser responsiveness during image work, verify the documented overall outfit generation budget and 14-day trip budget, and record any timeouts and fallback. No timings are available. [Performance targets](../WARDROBE_BUILD_SPEC.md#114-performance-and-usability-targets-engineering-targets-not-guarantees)

## Release blockers

- **Windows build and end-to-end acceptance.** Build the current API and browser bundle, then demonstrate fresh owner setup and the wardrobe, outfit, wear and trip flows. Include signed-out access, CSRF, provider-disabled behavior and restart persistence. [P0 release definition](../WARDROBE_BUILD_SPEC.md#12-definition-of-a-minimum-viable-release)
- **WR-04 behavior on the target host.** Run the opt-in pixel check and inspect representative supported garment images. Verify transparent derivatives, preserved originals and thumbnails, and manual review after failure. [Opt-in integration case](release-verification-suite.md#opt-in-local-background-removal) · [WR-04 verification](background-removal.md#owner-verification)
- **Recovery and iPhone acceptance.** Rehearse backup and restore into a new root and compare the restored media and records. Verify trusted LAN HTTPS plus camera and gallery upload on the actual iPhone. If the browser installation slice ships with this release, also verify install and launch on Windows and iPhone. [Backup procedure](backup-and-restore.md) · [Device checklist](windows-and-phone.md) · [Installation guide](install-web-app.md)
- **Automated and performance evidence.** Run the integration and Chromium suites on the release outputs and capture the performance fixture measurements on the target PC. Verify keyboard and accessibility behavior on the target browsers. Weather case T15 is required if automatic weather is enabled. [Coverage and commands](release-verification-suite.md) · [Test matrix](../WARDROBE_BUILD_SPEC.md#111-required-test-matrix)
- **Existing data compatibility.** If the release must carry over older data, confirm a data-preserving path for those schemas. A WP-09 database or backup requires a compatible schema before running the current branch, which includes the P1 favourites field. [Schema compatibility](wardrobe-enhancements.md#favourites-and-laundry)
