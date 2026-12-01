# Experiment for PR #1814, not for merge: keep only Latin/Greek/Cyrillic and symbol characters in PP-OCRv6 rec small.
# Usage: python trim_rec.py PP-OCRv6_rec_small.onnx rec_latin.onnx
import sys, numpy as np, onnx
from onnx import numpy_helper
m = onnx.load(sys.argv[1])
chars = [p.value for p in m.metadata_props if p.key == 'character'][0].split('\n')
# Index 0 is the CTC blank, 1..n the characters, n+1 the space
keep = [0] + [i + 1 for i, c in enumerate(chars) if c and (ord(c[0]) < 0x530 or 0x2000 <= ord(c[0]) < 0x2C00)] + [len(chars) + 1]
inits = {i.name: i for i in m.graph.initializer}
for name in ['linear_8.w_0', 'linear_8.b_0']:  # the last MatMul + Add before the Softmax
    a = numpy_helper.to_array(inits[name])[..., keep]
    inits[name].CopyFrom(numpy_helper.from_array(np.ascontiguousarray(a), name))
for p in m.metadata_props:
    if p.key == 'character':
        p.value = '\n'.join(chars[i - 1] for i in keep[1:-1])
m.graph.output[0].type.tensor_type.shape.dim[2].dim_value = len(keep)
onnx.save(m, sys.argv[2])
print('classes', len(keep))
