"""Writes the networks the tests cut with: they take and give what the real ones do, and find what is dark.

Run with: uv run --no-project --with onnx,numpy python tests/Networks/make.py
"""
import pathlib

import numpy as np
import onnx
from onnx import TensorProto as T, helper as h, numpy_helper as n

FOLDER = pathlib.Path(__file__).parent


def save(name, nodes, inputs, outputs, constants):
    graph = h.make_graph(
        nodes, name,
        [h.make_tensor_value_info(key, T.FLOAT, shape) for key, shape in inputs],
        [h.make_tensor_value_info(key, T.FLOAT, shape) for key, shape in outputs],
        [n.from_array(np.array(value, kind), key) for key, value, kind in constants])
    model = h.make_model(graph, opset_imports=[h.make_opsetid("", 17)], ir_version=8)
    onnx.checker.check_model(model)
    (FOLDER / name).write_bytes(model.SerializeToString())


# BiRefNet: planes of evened out colours in, one plane of doubts out; below the middle grey it is the subject.
save("subject.onnx",
     [h.make_node("ReduceMean", ["input_image"], ["grey"], axes=[1], keepdims=1), h.make_node("Mul", ["grey", "steep"], ["output_image"])],
     [("input_image", [1, 3, 1024, 1024])], [("output_image", [1, 1, 1024, 1024])], [("steep", -8.0, np.float32)])

# The looking network of SAM: rows of colours in; what it saw is the darkness of every pixel.
save("looking.onnx",
     [h.make_node("ReduceMean", ["input_image"], ["grey"], axes=[2], keepdims=0), h.make_node("Sub", ["middle", "grey"], ["dark"]),
      h.make_node("Div", ["dark", "soft"], ["doubts"]), h.make_node("Reshape", ["doubts", "shape"], ["image_embeddings"])],
     [("input_image", ["height", "width", 3])], [("image_embeddings", [1, 1, 684, 1024])],
     [("middle", 127.0, np.float32), ("soft", 16.0, np.float32), ("shape", [1, 1, 684, 1024], np.int64)])

# The outlining network of SAM: it repeats what was seen, whatever the box, and is always as sure.
save("outlining.onnx",
     [h.make_node("Identity", ["image_embeddings"], ["masks"]), h.make_node("ReduceMax", ["has_mask_input"], ["none"], keepdims=0),
      h.make_node("Add", ["none", "sureness"], ["iou_predictions"])],
     [("image_embeddings", [1, 1, 684, 1024]), ("point_coords", [1, "points", 2]), ("point_labels", [1, "points"]),
      ("mask_input", [1, 1, 256, 256]), ("has_mask_input", [1]), ("orig_im_size", [2])],
     [("masks", [1, 1, 684, 1024]), ("iou_predictions", [1, 1])], [("sureness", [[0.9]], np.float32)])
