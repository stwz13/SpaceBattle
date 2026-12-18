"""Check the isolated console publication before allowing execution."""
import json
from pathlib import Path
import sys


def check(folder):
    expected = {"CoreProbe", "SpaceBattle.Lib", "Platform.Runtime", "Platform.Contracts", "core", "scopes"}
    graph = json.loads((folder / "CoreProbe.deps.json").read_text(encoding="utf-8-sig"))
    dependencies = {item.split("/")[0] for item in graph["libraries"]}
    binaries = {item.stem for item in folder.rglob("*.dll")}
    allowed = expected | {"Microsoft.CodeAnalysis.Common", "Microsoft.CodeAnalysis.CSharp",
                          "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.resources",
                          "Microsoft.CodeAnalysis.CSharp.resources"}
    unexpected = (dependencies | binaries) - allowed
    missing = expected - (dependencies & binaries)
    if unexpected or missing:
        raise AssertionError((folder, "unexpected", sorted(unexpected), "missing", sorted(missing)))


if __name__ == "__main__":
    check(Path(sys.argv[1]))
