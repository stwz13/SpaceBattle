import argparse
import hashlib
import json
import os
import stat
from pathlib import Path


def raise_walk_error(error):
    raise error


def fingerprint(root):
    files = {}
    for folder, directories, filenames in os.walk(root, onerror=raise_walk_error):
        for name in directories + filenames:
            if name == ".git":
                if name in directories:
                    directories.remove(name)
                continue

            path = Path(folder) / name
            attributes = path.lstat()
            relative = path.relative_to(root).as_posix()
            if path.is_symlink() or getattr(attributes, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                if name in directories:
                    directories.remove(name)
                files[relative] = ["link", os.readlink(path)]
            elif stat.S_ISREG(attributes.st_mode):
                with path.open("rb") as stream:
                    digest = hashlib.file_digest(stream, "sha256").hexdigest()
                files[relative] = ["file", stat.S_IMODE(attributes.st_mode), digest]
    return files


def check(before, after):
    changed = False
    for path in sorted(before.keys() - after.keys()):
        print(f"D\t{path}")
        changed = True
    for path in sorted(before.keys() & after.keys()):
        if before[path] != after[path]:
            print(f"M\t{path}")
            changed = True
    for path in sorted(after.keys() - before.keys()):
        print(f"A\t{path}")
    return int(changed)


def main():
    parser = argparse.ArgumentParser(description="Check that existing repository files are untouched.")
    parser.add_argument("action", choices=["capture", "check"])
    parser.add_argument("root", type=Path)
    parser.add_argument("baseline", type=Path)
    args = parser.parse_args()

    root = args.root.resolve(strict=True)
    baseline = args.baseline.resolve()
    if not root.is_dir():
        parser.error("root must be a directory")
    if baseline.is_relative_to(root):
        parser.error("store the baseline outside the repository")

    if args.action == "capture":
        snapshot = {"root": str(root), "files": fingerprint(root)}
        with baseline.open("x", encoding="utf-8") as stream:
            json.dump(snapshot, stream, sort_keys=True)
        print(f"Recorded {len(snapshot['files'])} existing files.")
        return 0

    snapshot = json.loads(baseline.read_text(encoding="utf-8"))
    if Path(snapshot["root"]) != root:
        parser.error("the baseline belongs to a different directory")
    return check(snapshot["files"], fingerprint(root))


if __name__ == "__main__":
    raise SystemExit(main())
