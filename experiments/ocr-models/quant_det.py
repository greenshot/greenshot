import glob, sys, numpy as np, onnx
from PIL import Image
from onnxruntime.quantization import quantize_dynamic, quantize_static, QuantType, QuantFormat, CalibrationDataReader
from onnxruntime.quantization.shape_inference import quant_pre_process
src = '/mnt/project-files/ocr/rapidocr-models/'
out = 'qm/'
def norm(a): return ((a.astype(np.float32) / 255 - 0.5) / 0.5)
imgs = [p for p in glob.glob('/mnt/project-files/**/*.png', recursive=True)][:40]
class Det(CalibrationDataReader):
    def __init__(self, name):
        self.it = iter(self.make(name))
    def make(self, name):
        for p in imgs:
            im = Image.open(p).convert('RGB')
            w, h = im.size
            r = min(1, 2000 / max(w, h)); w, h = max(32, round(w*r/32)*32), max(32, round(h*r/32)*32)
            a = np.asarray(im.resize((w, h)))[:, :, ::-1]  # BGR
            yield {name: norm(a).transpose(2, 0, 1)[None]}
    def get_next(self): return next(self.it, None)
quant_pre_process(src + 'PP-OCRv6_det_small.onnx', out + 'det_pre.onnx', skip_optimization=False, skip_symbolic_shape=True)
from onnx import version_converter
m13 = version_converter.convert_version(onnx.load(out + 'det_pre.onnx'), 13); onnx.save(m13, out + 'det_pre13.onnx')
name = m13.graph.input[0].name
quantize_static(out + 'det_pre13.onnx', out + 'det_int8.onnx', Det(name), quant_format=QuantFormat.QDQ,
                activation_type=QuantType.QUInt8, weight_type=QuantType.QInt8, per_channel=True)
#quantize_dynamic(src + 'PP-OCRv6_rec_small.onnx', out + 'rec_int8.onnx', weight_type=QuantType.QInt8)
print('ok', len(imgs))
