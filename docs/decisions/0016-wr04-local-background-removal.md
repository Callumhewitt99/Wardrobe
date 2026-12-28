# ADR 0016 — Local foreground segmentation for WR-04

Status: Accepted by owner

Date: 2026-12-28

Use the CPU U²-Net-p foreground model in a separate, optional Python process. Pin the ONNX export by SHA-256 and install explicitly pinned CPU dependencies into an owner-controlled environment. Scope the adapter to a public model and local computation. The app supplies a bounded RGB frame and receives a fixed-size alpha mask. No raw upload, private filename, or provider credential is passed to inference. [Owner setup](../background-removal.md)

The shared Skia path sizes the inference frame and applies the mask to an in-memory copy at original dimensions. Existing alpha is multiplied by the mask. Reject masks that do not both retain and remove visible regions. Store the PNG as Processed in the existing derivative pipeline. Leases protect against stale writes, and backup already includes referenced image objects under the existing schema.

Default to disabled and allow the host owner to opt into local mode. Keep a deterministic unavailable development mode. Use configuration and mask errors for terminal failures and bounded retries for transient failures. The original stays available after either outcome. Target-host derivative quality and end-to-end job evidence remain open in the release record. [Release blockers](../release-readiness.md#release-blockers)
