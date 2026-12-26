r"""Splits a Windows player into the packages of a release and lists every file in them.

  python tools/release_packages.py Builds/<player> <new folder> 0.1.0
  python tools/release_packages.py --check <folder with packages or an installed game>

The build stays as it is: a package is made of hard links to its files, so it takes no extra room. To install a package,
copy its folder over the game's folder. To remove it, delete the files its list names. Saves are kept elsewhere.
"""
from concurrent.futures import ThreadPoolExecutor
from fnmatch import fnmatch
import getpass
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import sys

ROOT = Path(__file__).resolve().parents[1]
MODELS = "*_Data/StreamingAssets/Models/"
# First match wins. None stays behind: debug information, and files no part of the game opens.
PACKAGES = [
    ("text", MODELS + "*.gguf", "Qwen/Qwen2.5-1.5B-Instruct-GGUF", "Apache-2.0"),
    ("pictures", MODELS + "sd-1.5/*", "stable-diffusion-v1-5, converted to ONNX", "CreativeML OpenRAIL-M"),
    ("pictures-nvidia", MODELS + "sdxl-turbo/*", "rocca/SDXL-Turbo-ONNX-FP16, onnxruntime-gpu 1.26, cuDNN 9.22",
     "Stability AI Non-Commercial Research Community License. DO NOT DISTRIBUTE before the terms are settled"),
    ("pictures-nvidia", "*/Plugins/x86_64/cudnn*", None, None),
    ("pictures-nvidia", "*/Plugins/x86_64/onnxruntime_providers_cuda.dll", None, None),
    ("pictures-nvidia", "*/Plugins/x86_64/onnxruntime_providers_tensorrt.dll", None, None),
    (None, "*/libtashkeel_model.ort", None, None),  # piper reads it for Arabic only
    ("voices", MODELS + "tts/*", "piper 1.2.0, en_US-libritts_r-medium, espeak-ng", "MIT, CC BY 4.0, GPL-3.0. See PAKETLER-VE-HAKLAR.md"),
    ("ear", MODELS + "stt/*", "whisper.cpp 1.9.2, ggml-base.en made from OpenAI Whisper base.en", "MIT"),
    ("core", MODELS + "manifest.json", "this project", "see THIRD-PARTY-NOTICES.txt"),
    (None, MODELS + "*", None, None),
    (None, "*DoNotShip*", None, None),
    ("core", "*_Data/StreamingAssets/Content/items.json", None, None),
    ("core", "*_Data/StreamingAssets/Content/economy_config.json", None, None),
    (None, "*_Data/StreamingAssets/Content/*", None, None),
    ("core", "*", None, None),
]
USER = getpass.getuser().encode()
SECRETS = (b"sk-or-v1-", b"sk-proj-", b"sk-ant-", b" PRIVATE KEY-----", b"Users\\" + USER, b"Users/" + USER)


def digest(path):
    seen = hashlib.sha256()
    with open(path, "rb") as f:
        while chunk := f.read(1 << 22):
            seen.update(chunk)
    return seen.hexdigest()


def listing(folder):
    with ThreadPoolExecutor(4) as pool:
        files = sorted(p for p in folder.rglob("*") if p.is_file() and not p.name.endswith(".package.json"))
        return [{"path": p.relative_to(folder).as_posix(), "size": p.stat().st_size, "sha256": h} for p, h in zip(files, pool.map(digest, files))]


def goods(items):
    """The rows of the item list that the game can hand out. The list itself comes from an older game."""
    known = set(re.findall(r'"([a-z0-9_]+)"', items.with_name("economy_config.json").read_text("utf-8-sig")))
    for source in (ROOT / "Assets/Scripts").rglob("*.cs"):
        known |= set(re.findall(r'"([a-z0-9_]+)"', source.read_text("utf-8-sig", "ignore")))
    rows = [row for row in json.loads(items.read_text("utf-8-sig"))["items"] if row["id"] in known]
    return json.dumps({"items": rows}, ensure_ascii=False, indent=1)


def split(build, out, version):
    if out.exists():
        sys.exit(f"{out} is there already")
    exe = next(build.glob("*.exe"), None)
    unused = set()
    listed = {entry["path"] for entry in json.loads(next(build.glob(MODELS + "manifest.json")).read_text("utf-8-sig"))}
    for file in sorted(p for p in build.rglob("*") if p.is_file()):
        path = file.relative_to(build).as_posix()
        package = next(name for name, pattern, *_ in PACKAGES if fnmatch(path, pattern))
        model = path.partition("/StreamingAssets/Models/")[2]
        if package in ("pictures", "pictures-nvidia") and model and model not in listed and not re.search(r"/(LICENSE|README)[^/]*$", model):
            package = None  # half of the converted model is for other uses
        if package is None:
            unused.add(path)
            continue
        target = out / package / path
        target.parent.mkdir(parents=True, exist_ok=True)
        if file.name == "items.json":
            target.write_text(goods(file), "utf-8", newline="\n")
        else:
            os.link(file, target)
    for package, name in (("core", "README.txt"), ("core", "THIRD-PARTY-NOTICES.txt"), ("core", "licenses/OFL-1.1.txt"),
                          ("text", "licenses/Apache-2.0.txt"), ("voices", "licenses/GPL-3.0.txt")):
        shutil.copy(ROOT / "Docs/release" / name, out / package)
    for package, _, source, licence in PACKAGES:
        if source is None:
            continue
        files = listing(out / package)
        facts = {"package": package, "version": version, "game": exe.name, "worksWith": version, "source": source, "licence": licence,
                 "bytes": sum(f["size"] for f in files), "install": "copy this folder over the game's folder",
                 "remove": "delete the files listed here" if package != "core" else "delete the game's folder, saves stay", "files": files}
        (out / package / f"ember-{package}.package.json").write_text(json.dumps(facts, indent=1), "utf-8", newline="\n")
        print(f"{package:16} {facts['bytes'] / 1e6:8.0f} MB {len(files):5} files")
    leaks = [f"{p.relative_to(out)} holds {mark.decode()}" for p in (out / "core").rglob("*") if p.is_file()
             for data in [p.read_bytes()] for mark in SECRETS if mark in data]
    print(f"left behind: {len(unused)} files, {sum((build / p).stat().st_size for p in unused) / 1e6:.0f} MB")
    return leaks


def check(folder):
    wrong = []
    for facts in sorted(folder.rglob("*.package.json")):
        home, package = facts.parent, json.loads(facts.read_text("utf-8"))
        with ThreadPoolExecutor(4) as pool:
            good = list(pool.map(lambda f: (home / f["path"]).is_file() and digest(home / f["path"]) == f["sha256"], package["files"]))
        wrong += [f"{package['package']}: {f['path']}" for f, ok in zip(package["files"], good) if not ok]
        print(f"{package['package']:16} {sum(good)} of {len(good)} files are as listed")
    return wrong


if __name__ == "__main__":
    if len(sys.argv) == 3 and sys.argv[1] == "--check":
        problems = check(Path(sys.argv[2]))
    elif len(sys.argv) == 4:
        problems = split(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3])
    else:
        sys.exit(__doc__)
    sys.exit("\n".join(["PROBLEMS"] + problems) if problems else 0)
