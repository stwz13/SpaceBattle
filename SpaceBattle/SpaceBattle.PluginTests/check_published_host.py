"""Verify the published Kestrel host with and without optional assemblies."""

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

PACKAGES = ("OrderFeedbackHost", "ServerStopHost", "RuleLibraryHost", "PlayerProgramHost", "PlayerTokenHost", "GameProjectionHost", "DockerProgramHost", "PeerTransferHost",
            "GameLobbyHost", "GameLobbyPlugin")


def verify(url, path, method, expected):
    try:
        with request.urlopen(request.Request(url + path, method=method), timeout=10) as response:
            status = response.status
    except error.HTTPError as failure:
        status = failure.code
        failure.close()
    if status != expected:
        raise AssertionError(f"{method} {path}: expected {expected}, received {status}")


def run(published, folder, minimal):
    excluded = [name + ".dll" for name in PACKAGES] if minimal else []
    shutil.copytree(published, folder, ignore=shutil.ignore_patterns(*excluded))
    for fixture in ("CounterProbe", "ChessProbe", "LampProbe"):
        if list(folder.rglob(fixture + ".dll")):
            raise AssertionError(f"Test assembly in host publication: {fixture}")
    for name in PACKAGES:
        if (folder / (name + ".dll")).is_file() == minimal:
            raise AssertionError(f"Incorrect package set for {name}, minimal={minimal}")

    with socket.socket() as reservation:
        reservation.bind(("127.0.0.1", 0))
        port = reservation.getsockname()[1]
    url = f"http://127.0.0.1:{port}"
    env = dict(os.environ, ASPNETCORE_URLS=url, Server__Jwt__Secret=secrets.token_hex(40),
               Server__Shutdown__OperatorToken=secrets.token_hex(32), ServerTransfer__OperatorToken=secrets.token_hex(32),
               Server__Snapshots__SnapshotOnStop="false", Server__Snapshots__RestoreOnStart="false")
    if minimal:
        # Docker follows the PlayerPrograms prerequisite without its own switch.
        for feature in ("OrderFeedback", "ServerStop", "RuleLibrary", "Projections", "PlayerTokens", "PlayerPrograms", "PeerTransfer", "Lobby"):
            env["Server__Modules__" + feature] = "false"
    host = subprocess.Popen(["dotnet", "exec", "--runtimeconfig", "SpaceBattle.Http.runtimeconfig.json",
                             "--additional-deps", "SpaceBattle.Http.deps.json", "UniversalHost.dll",
                             "--serve", "modules/server.json"], cwd=folder, env=env)
    try:
        deadline = time.monotonic() + 30
        while True:
            if host.poll() is not None:
                raise RuntimeError(f"Host exited with {host.returncode}")
            if time.monotonic() >= deadline:
                raise TimeoutError("Host startup timed out")
            try:
                with socket.create_connection(("127.0.0.1", port), timeout=1):
                    break
            except OSError:
                time.sleep(0.1)
        verify(url, "/messages", "POST", 401)
        verify(url, "/games/demo/rules/lobby", "POST", 404 if minimal else 401)
        verify(url, "/games/demo/rules/1/preview", "GET", 404 if minimal else 401)
        verify(url, "/games/demo/rules/live", "GET", 404 if minimal else 401)
        verify(url, "/rule-library", "GET", 404 if minimal else 200)
        verify(url, "/games/demo/orders/11111111-1111-1111-1111-111111111111", "GET", 404 if minimal else 401)
        verify(url, "/operations/server/stop/soft", "POST", 404 if minimal else 401)
        verify(url, "/games/demo/transfer", "POST", 404 if minimal else 401)
        verify(url, "/operations/transfers", "GET", 404 if minimal else 401)
        verify(url, "/internal/game-transfers/messages", "POST", 404 if minimal else 401)
        verify(url, "/games/demo/state", "GET", 404 if minimal else 401)
        verify(url, "/games/demo/result", "GET", 404 if minimal else 401)
        verify(url, "/programs/languages", "GET", 404 if minimal else 200)
        verify(url, "/auth/player-token", "POST", 404 if minimal else 400)
    finally:
        if host.poll() is None:
            host.terminate()
        try:
            host.wait(timeout=10)
        except subprocess.TimeoutExpired:
            host.kill()
            host.wait(timeout=5)


if __name__ == "__main__":
    for minimal in (False, True):
        with tempfile.TemporaryDirectory() as root:
            run(Path(sys.argv[1]), Path(root) / "host", minimal)
