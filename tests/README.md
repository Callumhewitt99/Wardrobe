# Wardrobe verification

The release verification suite uses xUnit against a disposable loopback API and Playwright Chromium against the built Angular bundle. A shared fixture generates synthetic data and runs the catalogue, upload and planning workload. The owner runs builds, suites and benchmarks from prebuilt release outputs. [Commands and coverage](../docs/release-verification-suite.md)
