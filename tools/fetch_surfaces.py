"""Fetch CC0 Poly Haven surface sets for the Oploo realism pass.

Idempotent: existing non-empty files are skipped, so re-running is cheap.
Downloads 2k jpg Diffuse / nor_gl / Rough for every set, plus arm for metals
(SurfaceBake packs the metallic map from arm: R = arm.B, A = 255 - arm.G).
Writes Game/Assets/Oploo/Surfaces/CREDITS.md (asset id + URL + licence + author).

Run from anywhere:  python tools/fetch_surfaces.py
Studio API reference (verified 2026-12-17): https://api.polyhaven.com/files/<id>
"""
from __future__ import annotations

import json
import urllib.error
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Game" / "Assets" / "Oploo" / "Surfaces"
UA = "OplooSurfaceFetcher/1.0 (Mozilla/5.0; Call of Oploo Zombies texture pipeline)"

# id -> (used for, metal)
NEW_SETS = {
    "worn_plaster_wall": ("interior plaster / limewash (Render, Plaster)", False),
    "worn_mossy_plasterwall": ("damp/mossy mill & garden plaster (MillPlaster)", False),
    "granite_tile": ("gravestones / church masonry (Limestone, Sill, Frame, Kerb)", False),
    "brown_planks_05": ("timber beams, doors, boards, pickets (Timber, Door, Board, SlateTrim)", False),
    "bark_brown_02": ("tree trunks and branches (Bark)", False),
    "metal_plate": ("metal plate for cordons, wrecks, bins (Graphite, Charcoal)", True),
    "rusty_metal_02": ("rust/metal for wrecks and roofs (Copper)", True),
    "dirt_floor": ("soil / bare earth (Soil)", False),
    "clay_roof_tiles_02": ("red clay roof tiles (Tile)", False),
    "cobblestone_floor_08": ("cobbles for church yard / mill (Cobble)", False),
    "denim_fabric_03": ("soft goods: coats, curtains, sofa, rugs (Coat, Fabric, Linen, Rug)", False),
    "brown_leather": ("leather sofa (Couch)", False),
}

# Already present in the repository before this pass; recorded for completeness.
EXISTING_SETS = {
    "brick_wall_001": "brick walls and facades (Brick, House, Sand, Clay, MillBase, Rose, Plinth)",
    "wood_floor_worn": "wood floors and decking (Oak, Deck)",
    "grey_roof_tiles": "grey slate roofs (Slate, MillRoof)",
    "worn_asphalt": "asphalt road (Asphalt)",
    "rectangular_paving": "footways, drives, parking (Footway, Drive, Parking)",
    "square_brick_paving": "pavers and cycle path (Pavers, Cycle)",
    "grass_ground": "grass and foliage relief (Grass, Leaf, Hedge)",
}

# Fallback table if the info API is unavailable on a rerun.
AUTHORS = {
    "brick_wall_001": ("Brick Wall 001", "Rob Tuytel, Dimitrios Savva"),
    "wood_floor_worn": ("Wood Floor Worn", "Dimitrios Savva"),
    "grey_roof_tiles": ("Grey Roof Tiles", "Rob Tuytel"),
    "worn_asphalt": ("Worn Asphalt", "Amal Kumar"),
    "rectangular_paving": ("Rectangular Paving", "Dimitrios Savva"),
    "square_brick_paving": ("Square Brick Paving", "Dimitrios Savva"),
    "grass_ground": ("Grass Ground", "Charlotte Baglioni"),
    "worn_plaster_wall": ("Worn Plaster Wall", "Dimitrios Savva"),
    "worn_mossy_plasterwall": ("Worn Mossy Plasterwall", "Amal Kumar"),
    "granite_tile": ("Granite Tile", "Charlotte Baglioni"),
    "brown_planks_05": ("Brown Planks 05", "Rob Tuytel"),
    "bark_brown_02": ("Bark Brown 02", "Rob Tuytel"),
    "metal_plate": ("Metal Plate", "Rob Tuytel"),
    "rusty_metal_02": ("Rusty Metal 02", "Rob Tuytel"),
    "dirt_floor": ("Dirt Floor", "eye-candy.xyz"),
    "clay_roof_tiles_02": ("Clay Roof Tiles 02", "Amal Kumar"),
    "cobblestone_floor_08": ("Cobblestone Floor 08", "Rob Tuytel"),
    "denim_fabric_03": ("Denim Fabric 03", "colormass, Rico Cilliers"),
    "brown_leather": ("Brown Leather", "Rob Tuytel"),
}

FILES = ("Diffuse", "nor_gl", "Rough")


def _get(url: str, timeout: int = 60) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read()


def _json(url: str):
    return json.loads(_get(url).decode("utf-8"))


def _download(url: str, target: Path) -> bool:
    if target.exists() and target.stat().st_size > 0:
        return False
    tmp = target.with_suffix(target.suffix + ".part")
    data = _get(url, timeout=120)
    tmp.write_bytes(data)
    tmp.replace(target)
    return True


def fetch_set(asset_id: str, metal: bool) -> tuple[int, int]:
    """Download the 2k jpg maps for one Poly Haven set. Returns (downloaded, skipped)."""
    files = _json("https://api.polyhaven.com/files/" + asset_id)
    wanted = list(FILES) + (["arm"] if metal else [])
    done = skipped = 0
    for key in wanted:
        entry = files.get(key)
        if not entry:
            print(f"  ! {asset_id}: no '{key}' map in Poly Haven files response")
            continue
        try:
            url = entry["2k"]["jpg"]["url"]
        except (KeyError, TypeError):
            print(f"  ! {asset_id}: no 2k jpg for '{key}'")
            continue
        target = OUT / f"{asset_id}_{key}.jpg"
        if _download(url, target):
            done += 1
            print(f"  fetched {target.name} ({target.stat().st_size // 1024} KB)")
        else:
            skipped += 1
    return done, skipped


def write_credits() -> None:
    lines = [
        "# Surface texture credits",
        "",
        "All Poly Haven assets on this page are licensed **CC0 1.0 Universal**",
        "(public domain dedication): https://creativecommons.org/publicdomain/zero/1.0/",
        "",
        "Downloaded at 2k jpg (Diffuse, nor_gl, Rough; plus arm for metals) by",
        "`tools/fetch_surfaces.py`. Metallic masks are packed by `Editor/SurfaceBake.cs`:",
        "R = arm.B (metal), A = 255 - arm.G, G = B = 0. Non-metal smoothness masks use",
        "`<set>_Smooth.png` with A = 255 - Rough.",
        "",
        "## Sets added in the realism pass",
        "",
        "| Asset id | Name | Author(s) | Maps | Used for | Source URL | Licence |",
        "|---|---|---|---|---|---|---|",
    ]
    for asset_id, (purpose, metal) in NEW_SETS.items():
        name, authors = AUTHORS.get(asset_id, (asset_id, "Poly Haven"))
        maps = "Diffuse, nor_gl, Rough" + (", arm" if metal else "")
        lines.append(
            f"| `{asset_id}` | {name} | {authors} | {maps} | {purpose} | "
            f"https://polyhaven.com/a/{asset_id} | CC0 1.0 |"
        )
    lines += [
        "",
        "## Sets already in the repository (recorded for completeness)",
        "",
        "| Asset id | Name | Author(s) | Used for | Source URL | Licence |",
        "|---|---|---|---|---|---|",
    ]
    for asset_id, purpose in EXISTING_SETS.items():
        name, authors = AUTHORS.get(asset_id, (asset_id, "Poly Haven"))
        lines.append(
            f"| `{asset_id}` | {name} | {authors} | {purpose} | "
            f"https://polyhaven.com/a/{asset_id} | CC0 1.0 |"
        )
    lines.append("")
    (OUT / "CREDITS.md").write_text("\n".join(lines), encoding="utf-8")


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    total_done = total_skipped = 0
    # Refresh author metadata from the info API when online; fall back silently.
    for asset_id in list(NEW_SETS) + list(EXISTING_SETS):
        try:
            info = _json("https://api.polyhaven.com/info/" + asset_id)
            AUTHORS[asset_id] = (info.get("name") or asset_id, ", ".join(info.get("authors") or []))
        except (urllib.error.URLError, TimeoutError, ValueError, OSError):
            pass
    for asset_id, (_purpose, metal) in NEW_SETS.items():
        print(f"{asset_id}{' (metal)' if metal else ''}")
        try:
            done, skipped = fetch_set(asset_id, metal)
        except (urllib.error.URLError, TimeoutError, ValueError, OSError) as exc:
            print(f"  ! failed: {exc}")
            continue
        total_done += done
        total_skipped += skipped
    write_credits()
    print(f"done: {total_done} downloaded, {total_skipped} already present; wrote {OUT / 'CREDITS.md'}")


if __name__ == "__main__":
    main()
