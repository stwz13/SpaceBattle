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


def play(root, published, fixtures, game, packages, command=None, args=None, expected=None):
    folder = root / game
    shutil.copytree(published, folder)
    players = ["p1", "p2"] if game in ("board", "combat") else ["p1"]
    key = secrets.token_hex(32)
    env = dict(os.environ, Server__Profile="full" if game == "combat" else "portable", Server__JwtSecret=key,
               Server__SnapshotOnStop="false", Server__RestoreOnStart="false")
    for name, package in packages.items():
        file = package + ".dll"
        shutil.copy2(fixtures / "TestPlugins" / file, folder)
        env["Server__GamePlugins__Packages__" + name] = file
    if game == "combat":
        for file in ("BattleContracts.dll", "Geometry.GameValues.dll"):
            shutil.copy2(fixtures / file, folder)
        env["Server__GamePlugins__SharedAssemblies__BattleContracts"] = "BattleContracts.dll"
    if command:
        env["Server__AllowedCommands__2"] = command
        env["Server__CommandTargets__" + command] = "id"
        env["Server__Players__p1__Commands__0"] = command
    for player in players:
        env[f"Server__Players__{player}__Items__0"] = "*"
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{sock.getsockname()[1]}"
    env["ASPNETCORE_URLS"] = url

    def call(method, path, data=None, player="p1"):
        payload = json.dumps(data).encode() if data is not None else None
        headers = {"Content-Type": "application/json", "Authorization": "Bearer " + token(key, player, game)}
        try:
            with request.urlopen(request.Request(url + path, payload, headers, method=method), timeout=10) as response:
                return response.read()
        except error.HTTPError as failure:
            raise AssertionError((game, path, failure.code, failure.read()[:300])) from failure

    host = subprocess.Popen(["dotnet", "SpaceBattle.Http.dll"], cwd=folder, env=env)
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
        print("Started", game, flush=True)
    finally:
        host.terminate()
        try:
            host.wait(timeout=10)
        except subprocess.TimeoutExpired:
            host.kill()
            host.wait(timeout=5)


if __name__ == "__main__":
    portable, full, fixtures = map(Path, sys.argv[1:])
    forbidden = {"Geometry.GameValues.dll", "BattleContracts.dll", "DockerProgramHost.dll", "PlayerProgramHost.dll",
                 "PlayerPrograms", "wwwroot", *[name + ".dll" for name in BATTLE.values()]}
    graph = json.loads((portable / "SpaceBattle.Http.deps.json").read_text(encoding="utf-8-sig"))
    dependencies = {name.split("/")[0] + ".dll" for name in graph["libraries"]}
    if dependencies & forbidden:
        raise AssertionError(dependencies & forbidden)
    leaked = [file for file in portable.rglob("*") if file.name in forbidden]
    if leaked:
        raise AssertionError(leaked)
    with tempfile.TemporaryDirectory() as temp:
        directory = Path(temp)
        play(directory, portable, fixtures, "counter", {"counter": "CounterProbe"}, "Increment",
             {"id": "total"}, {"count": 1})
        play(directory, portable, fixtures, "board", {"board": "ChessProbe"}, "ChessMove",
             {"id": "white", "from": "e2", "to": "e4"}, {"turn": "black"})
        play(directory, portable, fixtures, "lamp", {"lamp": "LampProbe"}, "Toggle",
             {"id": "switch"}, {"lit": True})
        play(directory, full, fixtures, "combat", BATTLE)
