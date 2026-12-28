"""Read one 320 x 320 RGB frame and write one grayscale foreground mask."""

import hashlib
from pathlib import Path
import sys


EDGE = 320
MODEL_SHA256 = "309c8469258dda742793dce0ebea8e6dd393174f89934733ecc8b14c76f4ddd8"
MAX_MODEL_BYTES = 5 * 1024 * 1024
CONFIGURATION_ERROR = 10
MASK_INCONCLUSIVE = 11
INFERENCE_ERROR = 12
PROTOCOL_ERROR = 13


def load_model(path):
    with path.open("rb") as source:
        model = source.read(MAX_MODEL_BYTES + 1)
    if len(model) > MAX_MODEL_BYTES or hashlib.sha256(model).hexdigest() != MODEL_SHA256:
        raise ValueError("The weights do not match the supported U2NETP export.")
    return model


def main():
    if len(sys.argv) != 2:
        return CONFIGURATION_ERROR

    expected_bytes = EDGE * EDGE * 3
    pixels = sys.stdin.buffer.read(expected_bytes + 1)
    if len(pixels) != expected_bytes:
        return PROTOCOL_ERROR

    try:
        model = load_model(Path(sys.argv[1]))
        import numpy as np
        import onnxruntime as onnx

        onnx.disable_telemetry_events()
        options = onnx.SessionOptions()
        options.execution_mode = onnx.ExecutionMode.ORT_SEQUENTIAL
        options.intra_op_num_threads = 1
        options.inter_op_num_threads = 1
        options.log_severity_level = 3
        session = onnx.InferenceSession(model, sess_options=options, providers=["CPUExecutionProvider"])
        input_info = session.get_inputs()
        outputs = session.get_outputs()
        if len(input_info) != 1 or not outputs or input_info[0].shape != [1, 3, EDGE, EDGE]:
            return CONFIGURATION_ERROR
    except Exception:
        # The host receives only an exit code. Never emit paths or native diagnostics.
        return CONFIGURATION_ERROR

    try:
        image = np.frombuffer(pixels, dtype=np.uint8).reshape(EDGE, EDGE, 3).astype(np.float32)
        peak = image.max()
        if peak == 0:
            return MASK_INCONCLUSIVE
        center = np.array([0.485, 0.456, 0.406], dtype=np.float32)
        scale = np.array([0.229, 0.224, 0.225], dtype=np.float32)
        image = (image / peak - center) / scale
        tensor = np.ascontiguousarray(image.transpose(2, 0, 1)[None, ...])
        prediction = session.run([outputs[0].name], {input_info[0].name: tensor})[0]
        if prediction.shape != (1, 1, EDGE, EDGE) or not np.isfinite(prediction).all():
            return INFERENCE_ERROR

        probabilities = prediction[0, 0]
        lowest, highest = probabilities.min(), probabilities.max()
        if lowest < 0 or highest > 1:
            return INFERENCE_ERROR
        if lowest > 0.35 or highest < 0.65:
            return MASK_INCONCLUSIVE
        # Make clear background/foreground fully transparent/opaque, retaining soft edges.
        matte = np.clip((probabilities - 0.06) / 0.88, 0, 1)
        alpha = np.rint(matte * 255).astype(np.uint8)
        minimum_region = EDGE * EDGE // 100
        if np.count_nonzero(alpha == 0) < minimum_region or np.count_nonzero(alpha == 255) < minimum_region:
            return MASK_INCONCLUSIVE

        sys.stdout.buffer.write(alpha.tobytes())
        sys.stdout.buffer.flush()
        return 0
    except Exception:
        return INFERENCE_ERROR


if __name__ == "__main__":
    sys.exit(main())
