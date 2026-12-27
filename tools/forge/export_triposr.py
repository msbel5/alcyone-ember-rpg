"""Takes TripoSR apart into the two files the game reads: figure.onnx looks at a picture, field.onnx is asked about spots.

Nothing here is part of the game, and the weights never go into Git. Needs Python 3.10, torch 2.6 with CUDA, onnx 1.17,
transformers, einops and omegaconf, the source of TripoSR (MIT, https://github.com/VAST-AI-Research/TripoSR) and its
config.yaml and model.ckpt (MIT, https://huggingface.co/stabilityai/TripoSR).

    python export_triposr.py <TripoSR source> <folder of config.yaml and model.ckpt> <output folder>

Put both files into StreamingAssets/Models/triposr and their size and SHA-256 into manifest.json.
"""
import hashlib
import os
import sys
import types

import torch
import torch.nn.functional as F

source, weights, out = sys.argv[1:4]
sys.path.insert(0, source)
# Imported by the source and not used here: one cuts pictures out, the other makes triangles.
sys.modules["rembg"] = types.ModuleType("rembg")
cubes = types.ModuleType("torchmcubes")
cubes.marching_cubes = None
sys.modules["torchmcubes"] = cubes
plain = torch.load
torch.load = lambda *a, **k: plain(*a, **{**k, "weights_only": True})  # numbers only, never code

from tsr.system import TSR  # noqa: E402


class Figure(torch.nn.Module):
    """A picture of 512 x 512, nought to one, becomes three planes of 40 x 64 x 64."""

    def __init__(self, model):
        super().__init__()
        self.model = model

    def forward(self, picture):
        model, eye, kind = self.model, self.model.image_tokenizer, self.model.tokenizer.embeddings.dtype
        picture = (picture.to(kind) - eye.image_mean[0].to(kind)) / eye.image_std[0].to(kind)
        seen = eye.model(picture, interpolate_pos_encoding=True).last_hidden_state
        planes = model.backbone(model.tokenizer(1), encoder_hidden_states=seen)
        return model.post_processor(model.tokenizer.detokenize(planes))[0].float()


class Field(torch.nn.Module):
    """How solid each spot is, as a logarithm, and its colour."""

    def __init__(self, model):
        super().__init__()
        self.decoder, self.radius = model.decoder, model.renderer.cfg.radius

    def forward(self, planes, points):
        at = points / self.radius
        at = torch.stack([at[:, [0, 1]], at[:, [0, 2]], at[:, [1, 2]]], 0)[:, None]
        told = self.decoder(F.grid_sample(planes, at, align_corners=False, mode="bilinear")[:, :, 0].reshape(120, -1).T)
        return told["density"][:, 0] - 1.0, torch.sigmoid(told["features"])


model = TSR.from_pretrained(weights, "config.yaml", "model.ckpt").eval()
os.makedirs(out, exist_ok=True)
rows = {0: "n"}
torch.onnx.export(Field(model), (torch.zeros(3, 40, 64, 64), torch.rand(1000, 3) - 0.5), os.path.join(out, "field.onnx"), input_names=["planes", "points"],
                  output_names=["solid", "colour"], dynamic_axes={"points": rows, "solid": rows, "colour": rows}, opset_version=17)
torch.onnx.export(Figure(model).cuda().half(), (torch.rand(1, 3, 512, 512).cuda(),), os.path.join(out, "figure.onnx"), input_names=["picture"], output_names=["planes"], opset_version=17)
for name in ("figure.onnx", "field.onnx"):
    data = open(os.path.join(out, name), "rb").read()
    print(name, len(data), hashlib.sha256(data).hexdigest())
