#!/usr/bin/env python3
"""Convert the saved UI workflow (egg_decal_generator.json) into an API prompt.

Used as a check that the workflow that ships is the workflow that actually runs: the
converter reads the file from the ComfyUI workflows folder, resolves links, and emits the
same /prompt payload the UI would send for this graph.

Only the node types used by this workflow are mapped, which keeps the script honest
rather than pretending to be a general converter.
"""
import json
import sys

WIDGETS = {
    "UNETLoader": ["unet_name", "weight_dtype"],
    "CLIPLoader": ["clip_name", "type", "device"],
    "VAELoader": ["vae_name"],
    "LoraLoaderModelOnly": ["lora_name", "strength_model"],
    "CLIPTextEncode": ["text"],
    "EmptyFlux2LatentImage": ["width", "height", "batch_size"],
    # UI adds a control_after_generate widget after seed that is not a node input.
    "KSampler": ["seed", None, "steps", "cfg", "sampler_name", "scheduler", "denoise"],
    "VAEDecode": [],
    "EggSeamlessHorizontal": ["method"],
    "UpscaleModelLoader": ["model_name"],
    "ImageUpscaleWithModel": [],
    "SaveImage": ["filename_prefix"],
}


def convert(path):
    wf = json.load(open(path))
    links = {l[0]: l for l in wf["links"]}
    prompt = {}
    for node in wf["nodes"]:
        if node.get("mode") == 2:
            continue
        ntype = node["type"]
        inputs = {}
        for entry in node.get("inputs", []):
            link_id = entry.get("link")
            if link_id is None:
                continue
            src = links[link_id]
            inputs[entry["name"]] = [str(src[1]), src[2]]
        for name, value in zip(WIDGETS.get(ntype, []), node.get("widgets_values", [])):
            if name is not None:
                inputs[name] = value
        prompt[str(node["id"])] = {"class_type": ntype, "inputs": inputs}
    return prompt


if __name__ == "__main__":
    src = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else None
    p = convert(src)
    text = json.dumps({"prompt": p}, indent=1)
    if out:
        open(out, "w").write(text)
        print(f"wrote {out} with {len(p)} nodes")
    else:
        print(text)
