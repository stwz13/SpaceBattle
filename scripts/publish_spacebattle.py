"""Publish an isolated UniversalHost with the SpaceBattle server profile."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys

root = Path(__file__).resolve().parents[1] / "SpaceBattle"
target = Path(sys.argv[1]).resolve()
target.mkdir(parents=True, exist_ok=False)
module = "Applications.SpaceBattle"
packages = json.loads((root / module / "packages.json").read_text())
output = Path("bin/Release/net10.0")


def build(action, name, *options):
    subprocess.run(["dotnet", action, str(root / name), "-c", "Release", "-m:4",
                    "-p:IsTransformWebConfigDisabled=true", *options], check=True)


build("publish", "UniversalHost", "-o", str(target))
build("publish", "SpaceBattle.Http", "-o", str(target))
build("build", module)
build("build", "Plugins/PluginLibraries.slnx")
for name in packages.values():
    shutil.copy2(root / "Plugins" / name / output / (name + ".dll"), target)
for file in ("BattleContracts.dll", "Geometry.GameValues.dll"):
    shutil.copy2(root / "Plugins/BattleRulesPlugin" / output / file, target)
shutil.copy2(root / "Plugins/Presets/StandardBattle.json", target)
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
    shutil.copy2(root / "Plugins" / plugin / output / (plugin + ".dll"), target)
    full[key] = {"Path": plugin + ".dll"}
settings["PlayerPrograms"]["Automatic"] = {"Only": True}
settings["Server"]["GamePlugins"] = {
    "Packages": {key: name + ".dll" for key, name in packages.items()},
    "SharedAssemblies": {"BattleContracts": "BattleContracts.dll"}
}
config.write_text(json.dumps(settings, indent=2), encoding="utf-8")
modules = target / "modules"
modules.mkdir()
dll = modules / (module + ".dll")
shutil.copy2(root / module / output / dll.name, dll)
profile = dict(Application=dict(Id=module, Version="1.0.0.0",
                                Sha256=hashlib.sha256(dll.read_bytes()).hexdigest()),
               Tenant="local", Instance="spacebattle", Owner=dict(Node="local", Generation=1))
(modules / "server.json").write_text(json.dumps(profile, indent=2), encoding="utf-8")
print("Published", target)
