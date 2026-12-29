# Release verification suite

The first slice uses xUnit integration cases against the built API, Playwright Chromium flows against the built browser bundle, and a repeatable performance workload. All harnesses create private, disposable data roots with synthetic records and images. The fixture starts only a loopback HTTPS API process. It generates a session password and certificate for each run, and uses deterministic providers or disabled mode. Integration HTTP trusts only the fixture certificate, and Chromium accepts only the fixture’s ephemeral public-key pin in its temporary browser profile. The browser fixture blocks requests outside its loopback origin. [xUnit runner](https://www.nuget.org/packages/xunit.v3/4.0.4) · [Playwright fixture API](https://playwright.dev/docs/test-fixtures)

## Owner-run commands

Run these from the repository root after building the solution in Release and the Angular production bundle. In a separate local setup step, install the pinned browser test package and its Chromium browser.

```powershell
npm --prefix tests/e2e ci --ignore-scripts
npm --prefix tests/e2e exec -- playwright install chromium
```

Run the built integration assembly, the browser suite, and the performance fixture independently:

```powershell
dotnet tests/Wardrobe.IntegrationTests/bin/Release/net10.0/Wardrobe.IntegrationTests.dll
npm --prefix tests/e2e test
dotnet tests/Wardrobe.Fixtures/bin/Release/net10.0/Wardrobe.Fixtures.dll performance
```

Default inputs are the Release API assembly under src/Wardrobe.Api/bin/Release/net10.0 and the Angular browser output under src/wardrobe-web/dist/wardrobe-web/browser. The owner can point WARDROBE_TEST_API_DLL, WARDROBE_TEST_FIXTURE_DLL, or WARDROBE_TEST_BROWSER_ROOT at equivalent prebuilt outputs. Supply only local build outputs from this repository. The fixtures choose their own data root and port. The separate **Owner release verification** workflow runs the automated suites when manually dispatched. [Workflow](../.github/workflows/release-verification.yml)

## Coverage in this slice

| Coverage | Included cases |
|---|---|
| Integration identity and catalogue | T01/T22 signed-out and unknown-image rejection, CSRF, authorized images and sign-out. T02 valid JPEG/PNG/WebP, EXIF orientation, invalid and truncated uploads and decoded dimensions. T03 idempotent replay. T07 search, archive, availability, drafts and pagination. T16 stale write rejection. |
| Integration background jobs | T04 deterministic recognition timeout, retries, disabled background fallback and manual approval. T05 an expired lease after host restart. T06 owner values survive tagging. T20 real mode with consent absent. |
| Integration planning and recovery | T08–T11 locks, invalid fake proposals and unavailable garments. T12–T14 itinerary, packing persistence and invalid range. T15 fake ambiguity, missing places, dates outside coverage and manual precedence. T17 offline backup/restore of a synthetic wardrobe, image, outfit and trip. T19 bounded occasion input and rejection of invented fake IDs. T21 immutable wear history and derived statistics after outfit edits. |
| Browser flows | Keyboard sign-in and responsive signed-out navigation, photo selection and approval, outfit save and wear logging, and trip packing across regeneration and reload. Each flow runs at desktop and narrow widths. |

This initial coverage does not close every case in the required matrix. Genuine WR-04 output, a crash during an actively executing job, edits racing a provider result, provider or storage failure during a plan write, corrupt backup rejection, and the full accessibility and actual-device checks still need evidence. The fake weather cases do not demonstrate real-provider coverage or all manual override paths. [Release gates](release-readiness.md#release-blockers)

## Performance workload

The fixture seeds 300 synthetic Ready garments with original and thumbnail objects. It warms the first catalogue page five times and records 40 full API responses without loading images. The JSON report includes p50/p95, sample count, and a 500 ms p95 target. It generates an approximately 5 MiB synthetic JPEG and records exact byte length, upload acknowledgement time and returned job states. It also measures one rule-based outfit generation and one fourteen-day trip plan. The output records runtime, OS, architecture and available memory for comparison on the owner’s host. The measurements describe the fixture and configuration used for that run.

No builds, tests, browser installations, application starts or performance runs were performed during implementation. [Implementation status](IMPLEMENTATION_STATUS.md)
