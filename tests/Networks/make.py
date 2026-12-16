"""Writes the networks of the tests: they take and give what the real ones do, find what is dark and tell colours apart.

Run with: uv run --no-project --with onnx,numpy,sentencepiece python tests/Networks/make.py
"""
import io
import pathlib

import numpy as np
import onnx
import sentencepiece
from onnx import TensorProto as T, helper as h, numpy_helper as n

FOLDER = pathlib.Path(__file__).parent


def save(name, nodes, inputs, outputs, constants):
    graph = h.make_graph(
        nodes, name,
        [h.make_tensor_value_info(key, T.INT64 if key == "input_ids" else T.FLOAT, shape) for key, shape in inputs],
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

# The half of SigLIP 2 that looks: planes of colours from -1 to 1 in; the vector of a picture is its mean colour over and over.
save("embedding.onnx",
     [h.make_node("ReduceMean", ["pixel_values"], ["colour"], axes=[2, 3], keepdims=0), h.make_node("Tile", ["colour", "times"], ["pooler_output"]),
      h.make_node("Flatten", ["pixel_values"], ["last_hidden_state"])],
     [("pixel_values", ["batch", 3, 224, 224])], [("last_hidden_state", ["batch", 150528]), ("pooler_output", ["batch", 768])], [("times", [1, 256], np.int64)])

# The half of SigLIP 2 that reads: 64 numbers of pieces in; the vector of a text counts its pieces, the empty ones left out.
save("reading.onnx",
     [h.make_node("OneHot", ["input_ids", "depth", "none_one"], ["pieces"], axis=-1), h.make_node("ReduceSum", ["pieces", "along"], ["counts"], keepdims=0),
      h.make_node("Mul", ["counts", "not_empty"], ["pooler_output"]), h.make_node("Identity", ["pieces"], ["last_hidden_state"])],
     [("input_ids", ["batch", 64])], [("last_hidden_state", ["batch", 64, 768]), ("pooler_output", ["batch", 768])],
     [("depth", 768, np.int64), ("none_one", [0.0, 1.0], np.float32), ("along", [1], np.int64), ("not_empty", [0.0] + [1.0] * 767, np.float32)])

# The vocabulary of words, with the same marks in the same places as Gemma's and as little done to a text before it is cut.
vocabulary = io.BytesIO()
sentencepiece.SentencePieceTrainer.train(
    sentence_iterator=iter(["a red dress on a white wall", "a blue car on the road", "красное платье у белой стены"] * 20), model_writer=vocabulary, model_type="bpe",
    vocab_size=360, pad_id=0, eos_id=1, bos_id=2, unk_id=3, byte_fallback=True, add_dummy_prefix=False, remove_extra_whitespaces=False,
    normalization_rule_name="identity", hard_vocab_limit=False, minloglevel=2)
(FOLDER / "pieces.model").write_bytes(vocabulary.getvalue())

# What TextPiecesTests expects.
reader = sentencepiece.SentencePieceProcessor(model_proto=vocabulary.getvalue())
for text in ["a red dress", "красное  платье", "a lemon 🍋"]:
    print(text, reader.encode(text) + [reader.eos_id()])
