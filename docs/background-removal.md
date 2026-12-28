# Local garment background removal

WR-04 adds an opt-in local processor for garment photos. A CPU U²-Net-p model predicts a foreground mask from a small pixel copy of the sanitized original. Threadkeep applies that mask to the original’s alpha channel and saves a separate Processed PNG at the same dimensions. The original and thumbnail remain available. This is a general foreground segmentation model. Use a single garment against a distinct backdrop and compare the result with the original, especially around fine edges. [U²-Net model](https://github.com/xuebinqin/U-2-Net) · [ONNX export release](https://github.com/danielgatis/rembg/releases/tag/v0.0.0)

## Owner setup

Install the pinned CPU dependencies into a private CPython 3.12 x64 virtual environment. The commands below are for the Windows host where the owner will run the app. On Linux use the corresponding virtual environment’s bin/python and a compatible x64 ONNX Runtime wheel. [ONNX Runtime CPU wheels](https://pypi.org/project/onnxruntime/1.32.0/)

```powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install --only-binary=:all: -r tools/image-processing/requirements.txt
```

Download **u2netp.onnx** manually from the rembg v0.0.0 release assets. Save it under a private host directory outside the served browser bundle. Keep weights and virtual environments out of the public repository. The expected SHA-256 is `309c8469258dda742793dce0ebea8e6dd393174f89934733ecc8b14c76f4ddd8`. The worker checks this digest against the exact bytes loaded before inference. [Release asset list](https://github.com/danielgatis/rembg/releases/expanded_assets/v0.0.0) · [Model checksum reference](https://huggingface.co/Heliosoph/u2net-onnx/blob/main/u2netp.onnx)

Set both absolute paths in the host’s protected environment and select the local mode. This example assumes the model was saved under the ignored local tools directory. Adjust the paths for the host’s own layout.

```powershell
$env:WARDROBE_BACKGROUND_PYTHON = (Resolve-Path .venv/Scripts/python.exe).Path
$env:WARDROBE_BACKGROUND_MODEL = (Resolve-Path .local-tools/models/u2netp.onnx).Path
$env:WARDROBE_BACKGROUND_MODE = 'local'
```

Restart the API after setting the environment. The owner-built API output includes the Python worker and requirements file in its image-processing directory. Keep the full API output together. Settings reports configuration readiness based on the mode and file paths. A job reports a safe setup error if the worker cannot load the installed runtime or pinned model.

## Run and recover a job

With local mode configured, new uploads queue a background removal job after the sanitized original is stored. In the garment’s Processing panel, retry a previously failed or unavailable background job after enabling the processor. For a garment with no recorded job, use **Remove background**. After a successful job, select **Background removed** next to **Original** and **Thumbnail**.

The job publishes a separate image through the existing leased, atomic write path. Processing failure, missing dependencies, an inconclusive mask or a timeout leaves the original view and manual review available. Setup problems and inconclusive masks stop without automatic repetition. Transient processing errors and timeouts use the existing bounded retry count. Use a different photo if the worker cannot separate foreground from backdrop.

The worker receives only a 320 × 320 RGB frame through a pipe. The model is loaded from a size-bounded local file, CPU computation is single-threaded, and the process has a 45-second inference budget within the existing 60-second job budget. The app discards worker diagnostics and applies a length-bounded alpha mask using the existing image decoder limits. Inference never downloads weights or sends photos to a provider. Recognition remains a separate host setting. [ONNX Runtime session options](https://onnxruntime.ai/docs/api/python/api_summary.html)

## Owner verification

With synthetic or owner-approved images on the target host, confirm a contrasting backdrop is transparent and edges and garment colours are recognizable. Compare the original before and after, verify the Processed PNG dimensions match it, and check authorized image access and old-item retry. Check the unavailable model and timeout paths leave manual review usable. This branch does not yet have an owner-run inference or quality result. [Implementation status](IMPLEMENTATION_STATUS.md)
