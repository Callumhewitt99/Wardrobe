# WP-09 release readiness

The local release source is on wp-09-local-release. Release verification is pending on the target Windows PC and iPhone. [Implementation status](IMPLEMENTATION_STATUS.md)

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

For an owner-approved rehearsal, use a fresh private instance with 300 synthetic Ready garments spread across footwear, tops, bottoms, one-pieces, layers and accessories. Keep source photos synthetic and outside Git, vary season and dress tags, and include available and unavailable items. Retain an example saved outfit, wear record and multi-day packing list for recovery review. Use a separate synthetic 5 MiB JPEG for the upload benchmark. The owner deferred runnable fixture and integration test scripts.

On the target PC record hardware, OS, release and configuration, dataset size, timing sample count, warm/cold conditions, and p50/p95. Target first-page catalog API p95 under 500 ms, excluding image decode. Check that the 5 MiB upload returns after persistence and queueing while processing continues separately. Observe memory and browser responsiveness during image work, verify the documented overall outfit generation budget and 14-day trip budget, and record any timeouts and fallback. No timings are available. [Performance targets](../WARDROBE_BUILD_SPEC.md#114-performance-and-usability-targets-engineering-targets-not-guarantees)

## Release blockers

- The required automated suite, runnable performance fixture, owner PC setup and recovery rehearsal, and actual iPhone review remain outstanding. Builds and tests were excluded from the implementation session.
- WR-04 still needs true background removal for the supported fixture images. The UI and Settings disclose the unavailable mode. Original and thumbnail access remain available.
- Earlier schemas require separate compatibility work where applicable. Owner setup creates a fresh database, and restore accepts the exact compatible schema. Earlier package acceptance did not exercise these release gates.
- WP-10 requires an accepted WP-09 release.
