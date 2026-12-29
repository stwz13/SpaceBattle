#!/usr/bin/env python3
"""Compile contact trees for SpaceBattle or preview source shape masks.

Examples:
    python generate_collisions.py --catalog --manifest shapes.json -o collision-trees.json
    python generate_collisions.py ship.png torpedo.png --scale 8 --show
    python generate_collisions.py --self-test
"""
import argparse
import json
import os
import subprocess
import sys
from pathlib import Path
from tempfile import NamedTemporaryFile, TemporaryDirectory

Cell = tuple[int, int]


# ---------------------------------------------------------------- shapes

def read_text_shape(path: Path) -> list[Cell]:
    rows = [line.rstrip("\n") for line in path.read_text(encoding="utf-8").splitlines()
            if line.strip() and not line.startswith(";")]
    return [(x, y) for y, row in enumerate(rows) for x, ch in enumerate(row) if ch == "#"]


def read_image_shape(path: Path, scale: int, alpha_threshold: int, rotation: int) -> list[Cell]:
    try:
        from PIL import Image
    except ImportError:
        sys.exit("Reading PNG needs Pillow: pip install pillow")
    image = Image.open(path).convert("RGBA")
    if rotation % 8:
        # 45 degrees per step, counter-clockwise; NEAREST keeps hard alpha edges
        image = image.rotate(45 * (rotation % 8), resample=Image.Resampling.NEAREST, expand=True)
    width, height = image.size
    pixels = image.load()
    cells = set()
    for y in range(height):
        for x in range(width):
            if pixels[x, y][3] >= alpha_threshold:
                cells.add((x // scale, y // scale))
    return sorted(cells)


def rotate_cells_90(cells: list[Cell], quarter_turns: int) -> list[Cell]:
    """Exact rotation of a text mask by 90 degrees counter-clockwise per quarter turn (y axis down)."""
    result = cells
    for _ in range(quarter_turns % 4):
        result = [(y, -x) for x, y in result]
    return result


def read_shape(path: Path, scale: int, alpha_threshold: int, rotation: int = 0) -> list[Cell]:
    if path.suffix.lower() == ".png":
        cells = read_image_shape(path, scale, alpha_threshold, rotation)
    else:
        if rotation % 2:
            sys.exit(f"{path}: 45-degree rotation needs a PNG sprite; text masks rotate by 90 degrees only")
        cells = rotate_cells_90(read_text_shape(path), (rotation % 8) // 2)
    if not cells:
        sys.exit(f"Shape {path} has no occupied cells (check --alpha and --scale)")
    return cells


def flip_y(cells: list[Cell]) -> list[Cell]:
    """Images grow downwards; use this when the game's y axis points up."""
    return [(x, -y) for x, y in cells]


def render(cells: list[Cell]) -> str:
    """ASCII picture of an anchored mask; 'O' marks the anchor (object position)."""
    xs = [x for x, _ in cells] + [0]
    ys = [y for _, y in cells] + [0]
    occupied = set(cells)
    rows = []
    for y in range(min(ys), max(ys) + 1):
        row = ""
        for x in range(min(xs), max(xs) + 1):
            if (x, y) == (0, 0):
                row += "O" if (x, y) in occupied else "+"
            else:
                row += "#" if (x, y) in occupied else "."
        rows.append(row)
    return "\n".join(rows)


def to_text_mask(cells: list[Cell]) -> str:
    ox = min(x for x, _ in cells)
    oy = min(y for _, y in cells)
    occupied = {(x - ox, y - oy) for x, y in cells}
    width = max(x for x, _ in occupied) + 1
    height = max(y for _, y in occupied) + 1
    return "\n".join("".join("#" if (x, y) in occupied else "." for x in range(width)) for y in range(height)) + "\n"


def anchor(cells: list[Cell], mode: str) -> list[Cell]:
    """Move the shape so that its anchor (the object's position) is at (0, 0)."""
    if mode == "topleft":
        ox = min(x for x, _ in cells)
        oy = min(y for _, y in cells)
    else:  # center of the bounding box, rounded down
        ox = (min(x for x, _ in cells) + max(x for x, _ in cells)) // 2
        oy = (min(y for _, y in cells) + max(y for _, y in cells)) // 2
    return [(x - ox, y - oy) for x, y in cells]


# ---------------------------------------------------------------- geometry

def minkowski_difference(a: list[Cell], b: list[Cell]) -> set[Cell]:
    """All offsets d = B.pos - A.pos at which some cell of A meets some cell of B."""
    return {(ax - bx, ay - by) for ax, ay in a for bx, by in b}


def load(path: Path, args, rotation: int) -> list[Cell]:
    cells = read_shape(path, args.scale, args.alpha, rotation)
    if args.flip_y:
        cells = flip_y(cells)
    return anchor(cells, args.anchor)


def shape_versions(mask: list[str], rotations: int) -> list[tuple[Cell, ...]]:
    if (not mask or len(mask) > 16 or not 1 <= len(mask[0]) <= 16
            or any(len(row) != len(mask[0]) or set(row) - {"#", "."} for row in mask)):
        raise ValueError("A shape needs a rectangular mask of at most 16 by 16 cells")
    if rotations not in (1, 4):
        raise ValueError("Specify 1 fixed orientation or 4 quarter-turn orientations")
    cells = [(x, y) for y, row in enumerate(mask) for x, cell in enumerate(row) if cell == "#"]
    if not cells:
        raise ValueError("A shape must occupy at least one cell")
    anchored = anchor(flip_y(cells), "center")
    return [tuple(sorted(rotate_cells_90(anchored, -turn))) for turn in range(rotations)]


def contact_tree(offsets: list[Cell], radius: int) -> list:
    """Each node clips the relative segment against its bounds in doubled coordinates."""
    xs, ys = zip(*offsets)
    node = [2 * min(xs) - radius, 2 * min(ys) - radius,
            2 * max(xs) + radius, 2 * max(ys) + radius]
    if len(offsets) == 1:
        return node
    axis = 0 if max(xs) - min(xs) >= max(ys) - min(ys) else 1
    ordered = sorted(offsets, key=lambda offset: offset[axis])
    middle = len(ordered) // 2
    return node + [contact_tree(ordered[:middle], radius), contact_tree(ordered[middle:], radius)]


def compile_catalog(manifests: list[Path], destination: Path) -> None:
    point = ((0, 0),)
    versions = {point: 0}
    kinds = {}
    for path in manifests:
        try:
            for kind, declaration in json.loads(path.read_text(encoding="utf-8-sig")).items():
                if not kind.strip() or kind in kinds:
                    raise ValueError(f"Empty or duplicate collision kind: {kind!r}")
                variants = shape_versions(declaration["mask"], declaration.get("rotations", 1))
                kinds[kind] = [versions.setdefault(variant, len(versions)) for variant in variants]
        except (ValueError, KeyError, TypeError, AttributeError) as error:
            raise ValueError(f"{path}: {error}") from error

    shapes = list(versions)
    trees = [
        [contact_tree(sorted(minkowski_difference(a, b)), 0 if a == b == point else 1) for b in shapes]
        for a in shapes
    ]
    destination.parent.mkdir(parents=True, exist_ok=True)
    temporary = None
    try:
        with NamedTemporaryFile("w", encoding="utf-8", dir=destination.parent, delete=False) as output:
            temporary = Path(output.name)
            json.dump({"version": 1, "kinds": kinds, "trees": trees}, output, separators=(",", ":"))
        temporary.replace(destination)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


def self_test() -> None:
    with TemporaryDirectory() as directory:
        root = Path(directory)
        manifest = root / "shapes.json"
        destination = root / "collision-trees.json"
        manifest.write_text(json.dumps({"Ship": {"mask": ["##"], "rotations": 4}}), encoding="utf-8")
        compile_catalog([manifest], destination)
        catalog = json.loads(destination.read_text(encoding="utf-8"))

    assert catalog["version"] == 1
    assert catalog["trees"][0][0] == [0, 0, 0, 0]
    forward, right, _, _ = catalog["kinds"]["Ship"]
    assert catalog["trees"][forward][0] == [-1, -1, 3, 1, [-1, -1, 1, 1], [1, -1, 3, 1]]
    assert catalog["trees"][right][0] == [-1, -1, 1, 3, [-1, -1, 1, 1], [-1, 1, 1, 3]]
    print("contact catalog self-test passed")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("shape_a", nargs="?", type=Path, help="shape of object A (.shape text mask or .png sprite)")
    parser.add_argument("shape_b", nargs="?", type=Path, help="shape of object B")
    parser.add_argument("--anchor", choices=["center", "topleft"], default="center",
                        help="which point of a shape is the object's position (default center)")
    parser.add_argument("--scale", type=int, default=1, help="PNG pixels per game cell (default 1)")
    parser.add_argument("--alpha", type=int, default=128, help="PNG alpha threshold 0-255 (default 128)")
    parser.add_argument("--flip-y", action="store_true", help="game y axis points up (images grow down)")
    parser.add_argument("--rotate-a", type=int, default=0, help="rotate A by N*45 degrees counter-clockwise")
    parser.add_argument("--rotate-b", type=int, default=0, help="rotate B by N*45 degrees counter-clockwise")
    parser.add_argument("--all-rotations", action="store_true",
                        help="preview all eight directions of both masks")
    parser.add_argument("--show", action="store_true", help="print the masks and stop (to check scale/alpha)")
    parser.add_argument("--export-shapes", type=Path, metavar="DIR",
                        help="also save the masks as editable .shape files into DIR")
    parser.add_argument("-o", "--output", type=Path, help="output path for the contact catalog")
    parser.add_argument("--self-test", action="store_true", help="run built-in checks and exit")
    parser.add_argument("--catalog", action="store_true", help="compile a catalog of contact trees")
    parser.add_argument("--manifest", type=Path, action="append", default=[], help="collision shape manifest")
    parser.add_argument("--plugin", type=Path, action="append", default=[],
                        help="read a matching .collision-shapes.json next to this plugin DLL if present")
    parser.add_argument("--package", default="collisions-v1", help="collision package identifier for --run")
    parser.add_argument("--run", nargs=argparse.REMAINDER, help="start the server after generation")
    args = parser.parse_args()

    if args.self_test:
        self_test()
        return
    if args.catalog:
        if args.output is None:
            parser.error("--catalog requires --output")
        if args.run == []:
            parser.error("--run requires a server command")
        try:
            for plugin in args.plugin:
                if not plugin.is_file():
                    raise ValueError(f"Plugin DLL not found: {plugin}")
            sidecars = (plugin.with_suffix(".collision-shapes.json") for plugin in args.plugin)
            manifests = list(dict.fromkeys(path.resolve() for path in
                                           [*args.manifest, *(path for path in sidecars if path.exists())]))
            compile_catalog(manifests, args.output)
        except (OSError, ValueError) as error:
            parser.exit(1, f"{error}\n")
        if args.run:
            environment = os.environ.copy()
            key = f"Server__GamePlugins__Settings__{args.package}"
            settings = json.loads(environment.get(key, "{}"))
            settings["catalogPath"] = str(args.output.resolve())
            environment[key] = json.dumps(settings)
            sys.exit(subprocess.call(args.run, env=environment))
        return
    if not (args.show or args.export_shapes):
        parser.error("use --catalog to compile contact trees, or --show or --export-shapes to preview masks")
    if not args.shape_a or not args.shape_b:
        parser.error("two shapes are required for a mask preview")

    pairs = [(ra, rb) for ra in range(8) for rb in range(8)] if args.all_rotations \
        else [(args.rotate_a, args.rotate_b)]

    for path, rotation in dict.fromkeys([(args.shape_a, pairs[0][0]), (args.shape_b, pairs[0][1])]):
        cells = load(path, args, rotation)
        if args.show:
            width = max(x for x, _ in cells) - min(x for x, _ in cells) + 1
            height = max(y for _, y in cells) - min(y for _, y in cells) + 1
            print(f"{path.name} (rotation {rotation}): {len(cells)} cells, {width}x{height}")
            print(render(cells))
            print()
        if args.export_shapes:
            args.export_shapes.mkdir(parents=True, exist_ok=True)
            target = args.export_shapes / f"{path.stem}_r{rotation}.shape"
            target.write_text(f"; from {path.name}, rotation {rotation}\n" + to_text_mask(cells), encoding="utf-8")
            print(f"mask -> {target}")


if __name__ == "__main__":
    main()
