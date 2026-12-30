# Release verification suite

The suite uses xUnit integration cases against the built API, Playwright Chromium flows against the built browser bundle, and a repeatable performance workload. The harness creates private, disposable data roots with synthetic records and images. It starts a loopback HTTPS API and generates a session password and certificate for each run. The default cases use deterministic or disabled providers. Integration HTTP trusts the fixture certificate, and Chromium accepts the fixture’s ephemeral public-key pin in its temporary browser profile. The browser fixture blocks requests outside its loopback origin. [xUnit runner](https://www.nuget.org/packages/xunit.v3/4.0.4) · [Playwright fixture API](https://playwright.dev/docs/test-fixtures)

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

## Coverage in source

| Coverage | Included cases |
|---|---|
| Integration identity and catalogue | T01/T22 signed-out and unknown-resource rejection, owner-scoped SQLite reads, CSRF, authorized images and sign-out. T02 JPEG/PNG/WebP, EXIF rotation, invalid uploads and proportional thumbnail dimensions. T03 replay and object counts. T07 filters and pagination. T16 stale write rejection. |
| Integration background jobs | T04 timeout, bounded retries and manual fallback. T05 a killed worker with an active lease, job recovery after restart and one derivative per kind. T06 an owner approval while recognition is paused, followed by stale-suggestion rejection. T09 invalid recognition category. T20 real mode with consent absent. |
| Integration planning, weather and restore | T08–T11 locks, invalid fake proposals and unavailable garments. T12–T14 packing, a failed replacement write inside the transaction and dates across the UK DST change. T15 simulated transport failure, ambiguous and missing places, partial or uncovered dates, owner-scoped weather context and manual precedence. T17 fresh-root restore, corrupt file and incompatible manifest rejection, and protection of an existing target. T19 occasion and HTTP body limits. T21 immutable wear history after outfit edits. |
| Browser flows | Keyboard sign-in, upload and manual approval, save and wear logging, trip packing and reload, corrupt upload recovery, availability changing in another tab, and stale preferences recovery. Chromium uses 1440, 768 and 375 pixel viewport widths. |
| WR-04 | Missing local runtime and model configuration preserves manual review and the original. An opt-in check exercises genuine transparent pixel output from the installed model. |

Release acceptance still requires suite execution, target-PC performance, actual-device and accessibility walkthroughs, and visual WR-04 checks on supported garments. The simulated weather failure runs through an in-memory HTTP handler. Live optional providers require separate owner verification if enabled. [Release gates](release-readiness.md#release-blockers)

## Opt-in local background removal

After installing the pinned local dependencies and weights on the owner’s machine, set these variables for the integration assembly command above. Substitute absolute paths to the installed files. [WR-04 setup](background-removal.md)

```powershell
$env:WARDROBE_TEST_ENABLE_LOCAL_BACKGROUND = "true"
$env:WARDROBE_TEST_BACKGROUND_PYTHON = "<absolute path to the local Python executable>"
$env:WARDROBE_TEST_BACKGROUND_MODEL = "<absolute path to u2netp.onnx>"
```

The opt-in test uses a generated garment and checks that the processed PNG has transparent background pixels and retains opaque garment pixels and source dimensions. It also compares the original bytes before and after the job. The fixture uses the existing offline worker and the supplied local files.

## Performance workload

The fixture seeds 300 synthetic Ready garments with original and thumbnail objects. It warms the first catalogue page five times and records 40 full API responses without loading images. The JSON report includes p50/p95, sample count, and a 500 ms p95 target. It generates an approximately 5 MiB synthetic JPEG and records exact byte length, upload acknowledgement time and returned job states. It also measures one rule-based outfit generation and one fourteen-day trip plan. The output records runtime, OS, architecture and available memory for comparison on the owner’s host. The measurements describe the fixture and configuration used for that run.

No builds, tests, browser installations, application starts or performance runs were performed during implementation. [Implementation status](IMPLEMENTATION_STATUS.md)
