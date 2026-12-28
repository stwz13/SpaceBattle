"""Run two real sessions in the published host and stop only the HTTP owner."""
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
from urllib import request, error


def verify(published, mode):
    with tempfile.TemporaryDirectory() as root:
        folder = Path(root) / "app"
        shutil.copytree(published, folder)
        manifest = {"Applications": {}, "Hosted": "server.json",
                    "HostedInstances": {"peer": {"Profile": "local.json", "Arguments": ["buddy"]}}}
        (folder / "modules" / "isolation.json").write_text(json.dumps(manifest), encoding="utf-8")
        token = secrets.token_hex(32)
        env = dict(os.environ, Server__Jwt__Secret=secrets.token_hex(40),
                   Server__Shutdown__OperatorToken=token, Server__Profile="minimal",
                   Server__Profiles__minimal__Modules__ServerStop__Path="ServerStopHost.dll",
                   Logging__LogLevel__Default="Information", Logging__LogLevel__Microsoft__Hosting__Lifetime="Information")
        log = folder / "session.log"
        with log.open("w") as output:
            process = subprocess.Popen(["dotnet", "exec", "--runtimeconfig", "SpaceBattle.Http.runtimeconfig.json",
                "--additional-deps", "SpaceBattle.Http.deps.json", "UniversalHost.dll",
                "--shared", "modules/isolation.json", "data", "operator", "--urls", "http://127.0.0.1:0"],
                cwd=folder, env=env, stdin=subprocess.PIPE, stdout=output, stderr=output, text=True)
            try:
                deadline = time.monotonic() + 30
                while True:
                    text = log.read_text(errors="replace")
                    address = re.search(r"Now listening on: http://127\.0\.0\.1:(\d+)", text)
                    if address:
                        break
                    if process.poll() is not None or time.monotonic() >= deadline:
                        raise RuntimeError(text[-2000:])
                    time.sleep(0.1)
                port = int(address[1])
                url = f"http://127.0.0.1:{port}/operations/server/stop/{mode}"
                try:
                    with request.urlopen(request.Request(url, method="POST"), timeout=10):
                        raise AssertionError("Unauthenticated shutdown accepted")
                except error.HTTPError as failure:
                    if failure.code != 401:
                        raise
                    failure.close()
                headers = {"Authorization": "Bearer " + token}
                with request.urlopen(request.Request(url, headers=headers, method="POST"), timeout=10) as reply:
                    assert reply.status == 202
                deadline = time.monotonic() + 15
                while True:
                    try:
                        with socket.create_connection(("127.0.0.1", port), timeout=4):
                            pass
                    except ConnectionRefusedError:
                        break
                    if time.monotonic() >= deadline:
                        raise TimeoutError("Stopped listener still accepts connections")
                    time.sleep(0.1)
                commands = [{"Target": "demo", "Hosted": True, "Operation": "save", "Path": "closed.json"},
                            {"Target": "buddy", "Transport": "peer", "Operation": "save", "Path": "buddy.json"}]
                process.communicate("".join(json.dumps(item) + "\n" for item in commands), timeout=20)
                result = log.read_text(errors="replace")
                if (process.returncode or not (folder / "buddy.json").is_file()
                        or (folder / "closed.json").exists() or "OperationCanceledException" not in result):
                    raise AssertionError(result[-2000:])
                print(mode, "shutdown isolated, peer checkpoint saved")
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait(timeout=10)


if __name__ == "__main__":
    for stop_mode in ("soft", "hard"):
        verify(Path(sys.argv[1]), stop_mode)
