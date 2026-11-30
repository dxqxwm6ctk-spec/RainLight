"""Extract only part of a .unitypackage into the project, shrinking big textures.

  MeshForge/.venv/Scripts/python.exe -I Tools/extract_unitypackage.py <pkg> <include-regex> [<exclude-regex>] [--max-tex 2048]

A .unitypackage is a tar.gz of folders named by GUID, each holding `asset`, `asset.meta`
and `pathname`. Keeping each asset's .meta keeps its GUID, so prefabs, materials and
models still find each other. Refuses packages that contain scripts.
"""
import io
import re
import sys
import tarfile
from pathlib import Path

from PIL import Image

PROJECT = Path(__file__).resolve().parent.parent


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    max_tex = 2048
    if "--max-tex" in sys.argv:
        max_tex = int(sys.argv[sys.argv.index("--max-tex") + 1])
        args = [a for a in args if a != str(max_tex)]
    pkg, include = args[0], re.compile(args[1])
    exclude = re.compile(args[2]) if len(args) > 2 else None

    entries = {}
    with tarfile.open(pkg, "r:gz") as tar:
        for m in tar:
            if not m.isfile():
                continue
            guid, leaf = m.name.split("/", 1) if "/" in m.name else (m.name, "")
            entries.setdefault(guid.strip("./"), {})[leaf] = tar.extractfile(m).read()

    paths = {g: e["pathname"].decode("utf-8").splitlines()[0] for g, e in entries.items() if "pathname" in e}
    scripts = [p for p in paths.values() if p.lower().endswith((".cs", ".dll", ".js", ".asmdef"))]
    if scripts:
        sys.exit(f"Refusing: package contains scripts: {scripts[:5]}")

    total, n = 0, 0
    for guid, rel in sorted(paths.items(), key=lambda kv: kv[1]):
        if not include.search(rel) or (exclude and exclude.search(rel)):
            continue
        e = entries[guid]
        dest = (PROJECT / rel).resolve()
        if PROJECT.resolve() not in dest.parents:
            print(f"skip (outside project): {rel}")
            continue
        dest.parent.mkdir(parents=True, exist_ok=True)
        if "asset.meta" in e:
            dest.with_name(dest.name + ".meta").write_bytes(e["asset.meta"])
        if "asset" not in e:            # a folder: its .meta is enough
            continue
        data = e["asset"]
        if dest.suffix.lower() in (".png", ".jpg", ".jpeg", ".tga"):
            with Image.open(io.BytesIO(data)) as im:
                if max(im.size) > max_tex:
                    k = max_tex / max(im.size)
                    small = im.resize((int(im.width * k), int(im.height * k)), Image.LANCZOS)
                    buf = io.BytesIO()
                    fmt = im.format or "PNG"
                    small.save(buf, format=fmt, **({"optimize": True} if fmt == "PNG" else {"quality": 92}))
                    data = buf.getvalue()
        dest.write_bytes(data)
        total += len(data); n += 1
        print(f"{len(data) / 1e6:7.1f} MB  {rel}")
    print(f"extracted {n} assets, {total / 1e6:.0f} MB")


if __name__ == "__main__":
    main()
