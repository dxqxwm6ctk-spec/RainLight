"""Copy Fab downloads (Epic Launcher vault cache) into the Unity project, shrinking textures.

  MeshForge/.venv/Scripts/python.exe -I Tools/import_fab.py

For every downloaded listing that has a glTF/GLB, copies it to Assets/Tiny/Art/Fab/<Name>/
keeping the folder layout the glTF expects, and resizes any texture larger than MAX_TEX
(same file name and format, so the glTF still points at it). Listings that are Unity
packages are left in the vault and imported from the editor (Tiny > Import Fab Packages).
Re-running skips listings that are already in the project.
"""
import shutil
import sys
from pathlib import Path

from PIL import Image

VAULT = Path(r"C:\ProgramData\Epic\EpicGamesLauncher\VaultCache\FabLibrary")
DEST = Path(__file__).resolve().parent.parent / "Assets" / "Tiny" / "Art" / "Fab"
MAX_TEX = 2048
TEX_EXT = {".png", ".jpg", ".jpeg", ".tga"}


def nice_name(folder: str) -> str:
    # "Wooden_House_3D_Asset-9b7e281b" -> "Wooden_House_3D_Asset"
    return folder.rsplit("-", 1)[0]


def shrink(path: Path) -> str:
    with Image.open(path) as im:
        w, h = im.size
        if max(w, h) <= MAX_TEX:
            return ""
        k = MAX_TEX / max(w, h)
        small = im.resize((max(1, int(w * k)), max(1, int(h * k))), Image.LANCZOS)
        fmt = im.format
        if fmt == "JPEG" and small.mode not in ("RGB", "L"):
            small = small.convert("RGB")
        small.save(path, format=fmt, **({"quality": 92} if fmt == "JPEG" else {"optimize": True}))
    return f"{w}->{small.size[0]}"


def main() -> None:
    if not VAULT.exists():
        sys.exit(f"No Fab vault at {VAULT}")
    DEST.mkdir(parents=True, exist_ok=True)
    for listing in sorted(p for p in VAULT.iterdir() if p.is_dir()):
        name = nice_name(listing.name)
        out = DEST / name
        if out.exists():
            print(f"skip   {name} (already imported)")
            continue

        models = [p for p in listing.rglob("*") if p.suffix.lower() in (".gltf", ".glb")]
        packages = list(listing.rglob("*.unitypackage"))
        if models:
            src_dir = models[0].parent           # keep the glTF's own folder (textures/, scene.bin ...)
            shutil.copytree(src_dir, out, ignore=shutil.ignore_patterns("metadata", "thumbnail.*"))
            resized = [f"{p.name} {r}" for p in out.rglob("*") if p.suffix.lower() in TEX_EXT and (r := shrink(p))]
            mb = sum(p.stat().st_size for p in out.rglob("*") if p.is_file()) / 1e6
            print(f"model  {name}: {models[0].name}, {len(resized)} textures shrunk, {mb:.0f} MB in project")
        elif packages:
            # Unity packages are imported straight from the vault (Unity menu: Tiny > Import Fab Packages).
            print(f"pkg    {name}: {packages[0].name} - import from Unity: Tiny > Import Fab Packages")
            continue
        else:
            print(f"wait   {name}: no glTF/GLB/unitypackage yet (still downloading, or Unreal-only)")
            continue
        thumb = next(listing.rglob("thumbnail.*"), None)
        if thumb:
            shutil.copy2(thumb, out / ("_preview" + thumb.suffix))


if __name__ == "__main__":
    main()
