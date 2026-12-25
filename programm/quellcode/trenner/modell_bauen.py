# Legt die Eingangsgröße des Netzes fest (32 Zeitschritte), damit die Grafikkarte schneller rechnet
import sys, onnx
m = onnx.load(sys.argv[1])
for v in list(m.graph.input) + list(m.graph.output):
    for i, w in enumerate((1, 4, 2048, 32)): d = v.type.tensor_type.shape.dim[i]; d.ClearField('dim_param'); d.dim_value = w
del m.graph.value_info[:]
onnx.checker.check_model(m); onnx.save(m, sys.argv[2])
