"""Publish an isolated UniversalHost with the SpaceBattle server profile."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys

repository = Path(__file__).resolve().parents[1]
game = repository / "SpaceBattle"
target = Path(sys.argv[1]).resolve()
target.mkdir(parents=True, exist_ok=False)
module = "Applications.SpaceBattle"
transport = "Transports.SpaceBattleHttp"
variant = sys.argv[2] if len(sys.argv) > 2 else "demo"
flags = {"demo": [], "full": [], "portable": ["-p:PortableGames=true"],
         "session": ["-p:PortableGames=true", "-p:JwtAuthentication=false"]}[variant]
packages = json.loads((game / module / "packages.json").read_text())
output = Path("bin/Release/net10.0")


def build(action, project, *options):
    subprocess.run(["dotnet", action, str(project), "-c", "Release", "-m:4",
                    "-p:IsTransformWebConfigDisabled=true", *options], check=True)


build("publish", repository / "Server/UniversalHost", "-o", str(target))
build("publish", game / "SpaceBattle.Http", "-o", str(target), *flags)
build("build", game / module)
build("build", game / transport, *flags)
if variant == "demo":
    build("build", game / "Plugins/PluginLibraries.slnx")
    for name in packages.values():
        shutil.copy2(game / "Plugins" / name / output / (name + ".dll"), target)
    for file in ("BattleContracts.dll", "Geometry.GameValues.dll"):
        shutil.copy2(game / "Plugins/BattleRulesPlugin" / output / file, target)
    shutil.copy2(game / "Plugins/Presets/StandardBattle.json", target)
    rules = json.loads((target / "StandardBattle.json").read_text(encoding="utf-8-sig"))
    rules["plugins"].append("automatic-program-battle-v1")
    rules["parameters"] = {"Fleet.Starting": {"fleets": {"p1": ["fighter"], "p2": ["fighter"]}},
                           "Programs.Automatic": True}
    (target / "AutomaticBattle.json").write_text(json.dumps(rules, indent=2), encoding="utf-8")
    config = target / "appsettings.json"
    settings = json.loads(config.read_text(encoding="utf-8-sig"))
    settings["Server"]["Profile"] = "full"
    full = settings["Server"]["Profiles"]["full"]["Modules"]
    for key, plugin in {"Programs": "AutomaticProgramBattleHost", "Playback": "BattlePlaybackHost",
                        "LocalGames": "LocalGamesHost"}.items():
        shutil.copy2(game / "Plugins" / plugin / output / (plugin + ".dll"), target)
        full[key] = {"Path": plugin + ".dll"}
    settings["PlayerPrograms"]["Automatic"] = {"Only": True}
    settings["Server"]["GamePlugins"] = {
        "Packages": {key: name + ".dll" for key, name in packages.items()},
        "SharedAssemblies": {"BattleContracts": "BattleContracts.dll"}
    }
    config.write_text(json.dumps(settings, indent=2), encoding="utf-8")
modules = target / "modules"
modules.mkdir()


def install(name):
    dll = modules / (name + ".dll")
    shutil.copy2(game / name / output / dll.name, dll)
    return dict(Id=name, Version="1.0.0.0", Sha256=hashlib.sha256(dll.read_bytes()).hexdigest())


profile = dict(Application=install(module), Packages=[install(transport)],
               Tenant="local", Instance="spacebattle", Owner=dict(Node="local", Generation=1),
               Workers=dict(Threads=2, Capacity=1024, Replicas=64))
(modules / "server.json").write_text(json.dumps(profile, indent=2), encoding="utf-8")
shutil.copy2(game / "SpaceBattle.Lib" / output / "SpaceBattle.Lib.deps.json", target)
local = dict(profile, Packages=[])
(modules / "local.json").write_text(json.dumps(local, indent=2), encoding="utf-8")
shared = dict(Applications={}, Hosted="local.json", **profile["Workers"])
(modules / "shared.json").write_text(json.dumps(shared, indent=2), encoding="utf-8")
print("Published", target)
