"""One entry point for the published applications and server demonstrations."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]


class DemoBuilder:
    def __init__(self, directory):
        self.directory = directory
        self.steps = []

    def add(self, name, script, *arguments):
        self.steps.append((name, [sys.executable, str(ROOT / script), *arguments]))
        return self

    def applications(self):
        report = self.directory / "installation.json"
        return (self.add("Ledger, Tickets, Booking", "SpaceBattle/Platform.Tests/check_install.py", report)
                .add("Journal recovery", "SpaceBattle/Platform.Tests/check_crash.py", report))

    def battle(self):
        server = self.directory / "server"
        return (self.add("Publish SpaceBattle", "scripts/publish_spacebattle.py", server)
                .add("SpaceBattle HTTP", "SpaceBattle/SpaceBattle.PluginTests/check_universal_battle.py", server))

    def run(self):
        for name, command in self.steps:
            print(f"Starting {name}", flush=True)
            subprocess.run(command, cwd=ROOT, check=True)
            print(f"PASS {name}", flush=True)


def demonstrate(options):
    directory = options.output
    if directory is None:
        directory = Path(tempfile.mkdtemp(prefix="platform-demo-"))
    else:
        directory = directory.resolve()
        directory.mkdir(parents=True, exist_ok=False)
    print(f"Output: {directory}", flush=True)
    plan = DemoBuilder(directory)
    if options.only != "battle":
        plan.applications()
    if options.only != "applications":
        plan.battle()
    plan.run()
    if options.serve:
        print("Serving http://127.0.0.1:5080 (Ctrl+C to stop)", flush=True)
        subprocess.run(["dotnet", "exec", "--runtimeconfig", "SpaceBattle.Http.runtimeconfig.json",
                        "--additional-deps", "SpaceBattle.Http.deps.json", "UniversalHost.dll", "--serve", "modules/server.json", "--urls", "http://127.0.0.1:5080"],
                       cwd=directory / "server", check=True)
    elif options.booking:
        report = json.loads((directory / "installation.json").read_text())
        work = Path(report["directory"])
        print("Booking ready. Enter one JSON request per line, EOF to exit.", flush=True)
        subprocess.run(["dotnet", "UniversalHost.dll", "modules/booking.json",
                        directory / "bookings", options.booking], cwd=work / "host", check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, help="new directory for reports and server files")
    parser.add_argument("--only", choices=["applications", "battle"], help="limit the automated checks")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--serve", action="store_true", help="keep the HTTP server running after verification")
    mode.add_argument("--booking", metavar="SUBJECT", help="open an interactive local booking session")
    args = parser.parse_args()
    if args.serve and args.only == "applications" or args.booking and args.only == "battle":
        parser.error("requested interactive module is excluded by --only")
    if args.serve and not os.environ.get("Server__Jwt__Secret"):
        parser.error("set Server__Jwt__Secret before --serve")
    try:
        demonstrate(args)
    except KeyboardInterrupt:
        sys.exit(130)
    except (OSError, subprocess.CalledProcessError) as error:
        sys.exit(f"Demo failed: {error}")
