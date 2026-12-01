Experiment for PR #1814, not for merge. PP-OCRv6_det_small_int8.onnx: PP-OCRv6 det small (Apache 2.0) converted to opset 13 and
statically quantized (QDQ, QUInt8 activations, QInt8 per-channel weights) with onnxruntime 1.32.0 quantize_static,
calibrated on 20 Greenshot screenshots (quant_det.py). Recognition INT8 was dropped: dynamic and static quantization both broke the text
(14% / 21% of the characters equal to the full model), MatMul-only was right but not faster.
