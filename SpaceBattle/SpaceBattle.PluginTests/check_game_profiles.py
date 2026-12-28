"""Run independent games in isolated published directories. Uses only the Python standard library."""
import base64
import hashlib
import hmac
import json
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
from urllib import request, error

BATTLE = dict(battle="BattleRulesPlugin", presentation="BattlePresentationPlugin",
              movement="MovementPlugin", single="SingleStepPathsPlugin", rotation="RotationPlugin",
              shooting="ShootingPlugin", refuel="RefuelPlugin", collisions="CollisionPlugin", damage="DamagePlugin")


def encode(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=")


def token(key, player, game):
    claims = dict(sub=player, game=game, iss="SpaceBattle", aud="Players", exp=int(time.time()) + 180)
    body = encode(b'{"alg":"HS256","typ":"JWT"}') + b"." + encode(json.dumps(claims).encode())
    return (body + b"." + encode(hmac.new(key.encode(), body, hashlib.sha256).digest())).decode()


def play(root, published, fixtures, game, packages, command=None, args=None, expected=None, session=None):
    print("Loading", game, published.name, flush=True)
    folder = root / game
    shutil.copytree(published, folder)
    players = ["p1", "p2"] if game in ("board", "combat") else ["p1"]
    key = secrets.token_hex(32)
    env = dict(os.environ, Server__Profile="full" if game == "combat" else "portable", Server__Jwt__Secret=key,
               Server__Snapshots__SnapshotOnStop="false", Server__Snapshots__RestoreOnStart="false")
    if session:
        env.pop("Server__Jwt__Secret")
        env.update(Server__Profile="probe", Probe__Game=game, Probe__Token=key,
                   Server__Profiles__probe__Modules__Session__Path=str(session.resolve(strict=True)))
        for module in ("RuleLibrary", "Lobby", "Projections"):
            env["Server__Profiles__probe__Modules__" + module] = "true"
    for name, package in packages.items():
        file = package + ".dll"
        shutil.copy2(fixtures / file, folder)
        env["Server__GamePlugins__Packages__" + name] = file
    if game == "combat":
        for file in ("BattleContracts.dll", "Geometry.GameValues.dll"):
            shutil.copy2(fixtures.parent / file, folder)
        env["Server__GamePlugins__SharedAssemblies__BattleContracts"] = "BattleContracts.dll"
    if command:
        env["Server__Authorization__AllowedCommands__2"] = command
        env["Server__Authorization__CommandTargets__" + command] = "id"
        env["Server__Authorization__Players__p1__Commands__0"] = command
    for player in players:
        env[f"Server__Authorization__Players__{player}__Items__0"] = "*"
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{sock.getsockname()[1]}"
    env["ASPNETCORE_URLS"] = url

    def call(method, path, data=None, player="p1"):
        payload = json.dumps(data).encode() if data is not None else None
        headers = {"Content-Type": "application/json", "Authorization": "Bearer " + (key if session else token(key, player, game))}
        try:
            with request.urlopen(request.Request(url + path, payload, headers, method=method), timeout=10) as response:
                return response.read()
        except error.HTTPError as failure:
            raise AssertionError((game, path, failure.code, failure.read()[:300])) from failure

    host = subprocess.Popen(["dotnet", "exec", "--runtimeconfig", "SpaceBattle.Http.runtimeconfig.json",
                             "--additional-deps", "SpaceBattle.Http.deps.json", "UniversalHost.dll",
                             "--serve", "modules/server.json"], cwd=folder, env=env)
    try:
        deadline = time.monotonic() + 30
        while True:
            if host.poll() is not None or time.monotonic() > deadline:
                raise RuntimeError(f"Cannot start {game}")
            try:
                call("GET", "/rule-library")
                break
            except error.URLError:
                time.sleep(.1)
        print("Executing", game, flush=True)
        rules = f"/games/{game}/rules"
        call("POST", rules + "/lobby", players)
        call("PUT", rules, dict(actions={}, plugins=list(packages)))
        for player in players:
            call("POST", rules + "/1/confirm", player=player)
        call("POST", rules + "/1/start")
        if command:
            call("POST", "/messages", dict(gameId=game, command=command, args=args))
            deadline = time.monotonic() + 8
            while True:
                state = json.loads(call("GET", f"/games/{game}/state"))
                if all(state.get(k) == v for k, v in expected.items()):
                    break
                if time.monotonic() > deadline:
                    raise AssertionError((game, state))
                time.sleep(.05)
        if session:
            invalid = request.Request(url + f"/games/{game}/state", headers={"Authorization": "Bearer invalid"})
            try:
                with request.urlopen(invalid, timeout=10):
                    raise AssertionError("Invalid session accepted")
            except error.HTTPError as failure:
                if failure.code != 401:
                    raise
        digest = hashlib.sha256((folder / "SpaceBattle.Lib.dll").read_bytes()).hexdigest()
        if digest != hashlib.sha256((published / "SpaceBattle.Lib.dll").read_bytes()).hexdigest():
            raise AssertionError(f"{game} changed the engine")
        print("Passed", game, published.name, "engine SHA256", digest, flush=True)
    finally:
        host.terminate()
        try:
            host.wait(timeout=10)
        except subprocess.TimeoutExpired:
            host.kill()
            host.wait(timeout=5)


def verify_distribution(folder, required, forbidden, prefixes=()):
    graph = json.loads((folder / "SpaceBattle.Http.deps.json").read_text(encoding="utf-8-sig"))
    dependencies = {name.split("/")[0] + ".dll" for name in graph["libraries"]}
    files = {file.name for file in folder.rglob("*")}
    unexpected = {name for name in files | dependencies if name in forbidden or name.startswith(prefixes)}
    missing = {name for name in required if not (folder / name).is_file()}
    if unexpected or missing:
        raise AssertionError((folder, "unexpected", unexpected, "missing", missing))


if __name__ == "__main__":
    if len(sys.argv) not in (4, 6, 7):
        sys.exit("Expected portable full fixtures [session session_dll [external_profile]]")
    portable, full, fixtures = map(Path, sys.argv[1:4])
    fixtures = fixtures / "TestPlugins"
    shared = {"SpaceBattle.Http.dll", "Game.Contracts.dll", "GameLobbyHost.dll", "GameProjectionHost.dll",
              "RuleLibraryHost.dll"}
    jwt = {"JwtValidationHost.dll", "JwtPlayerAdapter.dll"}
    fleet = {"FleetOrdersHost.dll", "FleetContracts.dll"}
    forbidden = fleet | {"Geometry.GameValues.dll", "BattleContracts.dll", "DockerProgramHost.dll",
                         "PlayerProgramHost.dll", "PlayerPrograms.dll", "PlayerPrograms", "wwwroot", *[n + ".dll" for n in BATTLE.values()]}
    verify_distribution(full, shared | jwt | fleet | {"PlayerPrograms.dll"}, {"SessionProbe.dll"})
    verify_distribution(portable, shared | jwt, forbidden | {"SessionProbe.dll"})
    with tempfile.TemporaryDirectory() as temp:
        directory = Path(temp)
        play(directory, portable, fixtures, "counter", {"counter": "CounterProbe"}, "Increment",
             {"id": "total"}, {"count": 1})
        play(directory, portable, fixtures, "board", {"board": "ChessProbe"}, "ChessMove",
             {"id": "white", "from": "e2", "to": "e4"}, {"turn": "black"})
        play(directory, portable, fixtures, "lamp", {"lamp": "LampProbe"}, "Toggle",
             {"id": "switch"}, {"lit": True})
        play(directory, full, fixtures, "combat", BATTLE)

        if len(sys.argv) == 7:
            profile = Path(sys.argv[6]).resolve(strict=True)
            play(directory, portable, profile.parent, **json.loads(profile.read_text(encoding="utf-8-sig")))

        if len(sys.argv) >= 6:
            session, probe = map(Path, sys.argv[4:6])
            verify_distribution(session, shared, forbidden | jwt | {"SessionProbe.dll"},
                                ("Microsoft.IdentityModel.", "System.IdentityModel."))
            play(directory / "session", session, fixtures, "lamp", {"lamp": "LampProbe"}, "Toggle",
                 {"id": "switch"}, {"lit": True}, session=probe)
