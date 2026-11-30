"""Download Poly Haven models (glTF, 1K textures) into the Unity project.

  python Tools/fetch_polyhaven.py flathead_screwdriver cardboard_box_01 ...

Resumable: files that already exist with the right size are skipped.
Poly Haven assets are CC0 - see https://polyhaven.com/license
"""
import json
import sys
import urllib.request
from pathlib import Path

DEST = Path(__file__).resolve().parent.parent / "Assets" / "Tiny" / "Art" / "PolyHaven"
UA = {"User-Agent": "unity-asset-fetch/1.0"}


def get(url: str) -> bytes:
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
        return r.read()


def download(url: str, path: Path, size: int) -> None:
    if path.exists() and path.stat().st_size == size:
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(path.suffix + ".part")
    for attempt in range(5):
        try:
            tmp.write_bytes(get(url))
            tmp.replace(path)
            return
        except Exception as e:  # weak connection: retry
            print(f"  retry {attempt + 1} {path.name}: {e}")
    raise RuntimeError(f"failed: {url}")


def fetch(asset_id: str, res: str = "1k") -> None:
    files = json.loads(get(f"https://api.polyhaven.com/files/{asset_id}"))
    g = files["gltf"][res]["gltf"]
    out = DEST / asset_id
    for rel, info in g.get("include", {}).items():
        download(info["url"], out / rel, info["size"])
    download(g["url"], out / f"{asset_id}.gltf", g["size"])
    print(f"ok {asset_id}")


def fetch_texture(asset_id: str, res: str = "1k") -> None:
    """Ground/surface texture: colour, normal (GL) and roughness maps as JPG."""
    files = json.loads(get(f"https://api.polyhaven.com/files/{asset_id}"))
    out = DEST.parent / "Textures" / asset_id
    for key, suffix in (("Diffuse", "diff"), ("nor_gl", "nor_gl"), ("Rough", "rough")):
        entry = files.get(key, {}).get(res, {}).get("jpg")
        if entry:
            download(entry["url"], out / f"{asset_id}_{suffix}_{res}.jpg", entry["size"])
    print(f"ok texture {asset_id}")


def fetch_hdri(asset_id: str, res: str = "2k") -> None:
    files = json.loads(get(f"https://api.polyhaven.com/files/{asset_id}"))
    entry = files["hdri"][res]["hdr"]
    download(entry["url"], DEST.parent / "HDRI" / f"{asset_id}_{res}.hdr", entry["size"])
    print(f"ok hdri {asset_id}")


if __name__ == "__main__":
    # Plain ids are models; prefix with tex: or hdri: for the other kinds.
    for a in sys.argv[1:]:
        try:
            if a.startswith("tex:"):
                fetch_texture(a[4:])
            elif a.startswith("hdri:"):
                fetch_hdri(a[5:])
            else:
                fetch(a)
        except Exception as e:
            print(f"FAILED {a}: {e}")
