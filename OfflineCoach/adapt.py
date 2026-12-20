from pathlib import Path
import onnx,numpy as np
from onnx import numpy_helper as nh
model=onnx.load("model.int8.onnx")
tensors={i.name:i for i in model.graph.initializer}
seen=set()
for n in model.graph.node:
    if n.op_type!="ConvInteger": continue
    # ORT CPU requires unsigned filters. Shift the filter and its zero point
    # together, so (q - zero) remains exactly unchanged.
    for j in (1,3):
        key=n.input[j]
        if key in seen:continue
        t=tensors[key]
        a=nh.to_array(t)
        assert a.dtype==np.int8
        t.CopyFrom(nh.from_array((a.astype(np.int16)+128).astype(np.uint8),key))
        seen.add(key)
print("Converted tensors",len(seen))
onnx.checker.check_model(model)
onnx.save(model,"win/model.int8.onnx")
