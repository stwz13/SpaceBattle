"""Exercise the published UniversalHost over the real SpaceBattle HTTP transport."""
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
from urllib import error, request
from check_game_profiles import token


def play(folder, program_only):
    key = secrets.token_hex(32)
    game = "universal-battle"
    env = dict(os.environ, Server__Jwt__Secret=key, Server__Snapshots__SnapshotOnStop="false",
               Server__Snapshots__RestoreOnStart="false")
    if not program_only:
        env["PlayerPrograms__Automatic__Only"] = "false"
    for player in ("p1", "p2"):
        prefix = "Server__Authorization__Players__" + player
        env[prefix + "__Items__0"] = "*"
        env[prefix + "__Commands__0"] = "FleetOrder"
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{sock.getsockname()[1]}"

    def call(method, path, body=None, player="p1", denied=None):
        payload = json.dumps(body).encode() if body is not None else None
        headers = {"Content-Type": "application/json"}
        if player:
            headers["Authorization"] = "Bearer " + token(key, player, game)
        try:
            with request.urlopen(request.Request(url + path, payload, headers, method=method), timeout=10) as response:
                return response.read()
        except error.HTTPError as failure:
            if failure.code == denied:
                return b"denied"
            raise AssertionError((path, failure.code, failure.read()[:500])) from failure

    command = ["dotnet", "exec", "--runtimeconfig", "SpaceBattle.Http.runtimeconfig.json",
               "--additional-deps", "SpaceBattle.Http.deps.json", "UniversalHost.dll", "--serve", "modules/server.json", "--urls", url]
    host = subprocess.Popen(command, cwd=folder, env=env)
    try:
        deadline = time.monotonic() + 30
        while True:
            if host.poll() is not None or time.monotonic() > deadline:
                raise RuntimeError("UniversalHost failed to start")
            try:
                call("GET", "/rule-library")
                break
            except error.URLError:
                time.sleep(.1)
        path = f"/games/{game}"
        assert call("GET", path + "/state", player=None, denied=401) == b"denied"
        assert json.loads(call("GET", "/players/me/program"))["language"] is None
        rules = json.loads((folder / "StandardBattle.json").read_text(encoding="utf-8-sig"))
        rules["parameters"] = {"Fleet.Starting": {"fleets": {"p1": ["fighter"], "p2": ["fighter"]}},
                               "Battle.Limits": {"battleRounds": 10000000, "projectileRounds": 1000}}
        call("POST", path + "/rules/lobby", ["p1", "p2"])
        call("PUT", path + "/rules", rules)
        for player in ("p1", "p2"):
            call("POST", path + "/rules/1/confirm", player=player)
        call("POST", path + "/rules/1/start")
        state = call("GET", path + "/state")
        fleets = {item["id"]: item["owner"] for item in json.loads(state)["items"]}
        assert fleets == {"fleet-1-1": "p1", "fleet-2-1": "p2"}, fleets
        order = dict(gameId=game, command="FleetOrder", args=dict(id="fleet-1-1", action="Shooting"))
        if program_only:
            assert call("POST", "/messages", order, denied=403) == b"denied"
            game = "automatic-battle"
            path = f"/games/{game}"
            automatic = json.loads((folder / "AutomaticBattle.json").read_text())
            call("POST", path + "/rules/lobby", ["p1", "p2"])
            call("PUT", path + "/rules", automatic)
            for player in ("p1", "p2"):
                call("POST", path + "/rules/1/confirm", player=player)
            print("Program-only profile blocks direct orders and accepts automatic battle rules")
            return
        call("POST", "/messages", order)
        deadline = time.monotonic() + 15
        while True:
            result = json.loads(call("GET", path + "/result"))
            if result["isFinished"]:
                assert result["winner"] == "p1", result
                print("UniversalHost battle passed", result)
                break
            if time.monotonic() > deadline:
                raise AssertionError((result, call("GET", path + "/state")[:900]))
            time.sleep(.1)
    finally:
        if host.poll() is None:
            host.terminate()
        try:
            host.wait(timeout=10)
        except subprocess.TimeoutExpired:
            host.kill()
            host.wait(timeout=5)


if __name__ == "__main__":
    for mode in (True, False):
        with tempfile.TemporaryDirectory() as tmp:
            play(Path(shutil.copytree(sys.argv[1], Path(tmp) / "server")), mode)
