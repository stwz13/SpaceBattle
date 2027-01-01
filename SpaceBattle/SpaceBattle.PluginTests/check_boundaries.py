"""Inventory direct build edges and possible runtime registrations before publication."""
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
SOURCE_TREES = ("Server", "SpaceBattle")
ALLOWED = {
    "Applications.SpaceBattle": {"Platform.Contracts", "SpaceBattle.Lib"},
    "Transports.SpaceBattleHttp": {"SpaceBattle.Http"},
    "Game.Contracts": set(),
    "Game.ModuleRuntime": {"Game.Contracts"},
    "SpaceBattle.GameIntegration": {"Game.ModuleRuntime", "SpaceBattle.Lib", "Platform.Loader"},
    "Platform.Contracts": set(),
    "Platform.Runtime": {"Platform.Contracts", "Reference/core", "Reference/scopes"},
    "BookingFixture": {"Platform.Contracts"},
    "LedgerFixture": {"Platform.Contracts"},
    "TicketsFixture": {"Platform.Contracts"},
    "Adapters.Http": {"Adapters.Execution", "FrameworkReference/Microsoft.AspNetCore.App"},
    "RegistryHost": {"Adapters.Http"},
    "Adapters.Extensions": {"Platform.Contracts"},
    "Adapters.Execution": {"Platform.Contracts", "Platform.Runtime"},
    "Adapters.Console": {"Platform.Runtime", "Adapters.Execution"},
    "UniversalHost": {"Platform.Runtime", "Platform.Loader", "Adapters.Execution", "Adapters.Console"},
    "Platform.Loader": {"Platform.Contracts"},
}


def validate(graph):
    def visit(name, path):
        if name in path:
            raise ValueError("cycle " + " -> ".join(path + [name]))
        for target in graph.get(name, []):
            if target not in ALLOWED.get(name, set()):
                raise ValueError("forbidden " + " -> ".join(path + [name, target]))
            if target in ALLOWED:
                visit(target, path + [name])
    for name in graph:
        if name in ALLOWED or name.startswith("Platform.") and name != "Platform.Tests":
            visit(name, [])


def validate_source(project, source):
    if project in {"SpaceBattle.Lib", "Applications.SpaceBattle", "SpaceBattle.Http"}:
        if re.search(r"\bnew\s+(?:[\w.]+[.])?(?:WorkerHost(?:Builder)?|ServerThread(?:Topology)?|Thread|Server)\s*\(", source):
            raise ValueError(f"Independent worker construction in {project}")
    if project in {"UniversalHost", "Adapters.Console"} and re.search(r"\(\s*IRequestSession\s*\)|\bIAddressedModule\b", source):
        raise ValueError("Use a typed session factory before activation")
    if project == "SpaceBattle.Http" and re.search(r"\b(?:BattleComposition\.Create|new\s+(?:GameSession|BattleApplication))\s*\(", source):
        raise ValueError("HTTP cannot create the battle session")
    if project in {"Platform.Contracts", "Platform.Runtime", "Platform.Loader", "UniversalHost", "Adapters.Console"}:
        if re.search(r"\bSpaceBattle\.|Messages\.Command\.|Server:Jwt:", source):
            raise ValueError(f"Game dependency in {project}")


def source_files(root, pattern):
    for name in SOURCE_TREES:
        yield from sorted((root / name).rglob(pattern))


def validate_server_references(root, project, tree):
    server = root / "Server"
    if not project.is_relative_to(server):
        return
    for reference in tree.iter("Reference"):
        if reference.get("Include") in ("core", "scopes"):
            dll = reference.get("Include") + ".dll"
            path = reference.get("HintPath", "").replace(chr(92), "/")
            if (project.parent / path).resolve() != server / "Assemblies" / dll:
                raise ValueError(f"Expected Server/Assemblies/{dll} in {project}")
    for reference in tree.iter("ProjectReference"):
        path = reference.attrib["Include"].replace("\\", "/")
        if not (project.parent / path).resolve().is_relative_to(server):
            raise ValueError(f"Server project {project.relative_to(root)} references {path} outside Server/")


def inventory(root):
    graph, packages, sites = {}, {}, []
    for project in source_files(root, "*.csproj"):
        tree = ET.parse(project)
        validate_server_references(root, project, tree)
        if project.stem in {"SpaceBattle.Http", "Applications.SpaceBattle", "SpaceBattle.Lib"}:
            if tree.findtext(".//OutputType", "Library") != "Library":
                raise ValueError(f"{project.stem} must be a library")
            if project.stem != "SpaceBattle.Http" and tree.getroot().get("Sdk") == "Microsoft.NET.Sdk.Web":
                raise ValueError(f"{project.stem} cannot require the web SDK")
        graph[project.stem] = sorted(
            Path(item.attrib["Include"].replace("\\", "/")).stem if item.tag == "ProjectReference"
            else item.tag + "/" + item.attrib["Include"]
            for item in tree.iter() if item.tag in ("Reference", "ProjectReference", "FrameworkReference", "PackageReference")
            and "Include" in item.attrib)
        assets = project.parent / "obj/project.assets.json"
        if assets.exists():
            packages[project.stem] = sorted(json.loads(assets.read_text(encoding="utf-8-sig"))["libraries"])
    for file in source_files(root, "*.cs"):
        if {"obj", "bin"}.intersection(file.parts):
            continue
        source = file.read_text(encoding="utf-8-sig")
        validate_source(file.relative_to(root).parts[1], source)
        for number, line in enumerate(source.splitlines(), 1):
            if re.search(r"Io[Cc]\w*\.|\.RegisterService|\.RequireDependency|Assembly\.Load|GetExportedTypes|static readonly", line):
                sites.append([file.relative_to(root).as_posix(), number, line.strip()])
    return dict(graph=graph, restored=packages, sites=sites)


if __name__ == "__main__":
    for project, source in (("Applications.SpaceBattle", "new Platform.Runtime.WorkerHost(1, 1, 1)"),
                            ("UniversalHost", "(IRequestSession)session"),
                            ("Adapters.Console", "using SpaceBattle.Lib;"),
                            ("SpaceBattle.Http", "BattleComposition.Create(binding, options)"),
                            ("Platform.Runtime", 'config["Server:Jwt:Secret"]')):
        try:
            validate_source(project, source)
        except ValueError:
            pass
        else:
            raise AssertionError(f"forbidden source accepted in {project}")
    report = inventory(ROOT)
    validate(report["graph"])
    for name in ("SpaceBattle.Lib", "Applications.SpaceBattle"):
        for dependency in report["graph"][name]:
            if "AspNetCore" in dependency or dependency.startswith("SpaceBattle.Http"):
                raise ValueError(f"Transport dependency in {name}: {dependency}")
    try:
        validate({"Game.Contracts": ["SpaceBattle.Lib"]})
    except ValueError as error:
        assert "Game.Contracts -> SpaceBattle.Lib" in str(error)
    else:
        raise AssertionError("forbidden dependency accepted")
    Path(sys.argv[1]).write_text(json.dumps(report, indent=2), encoding="utf-8")
