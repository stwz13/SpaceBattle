"""Exercise the actual registry over loopback and kill the client at a CAS boundary."""
from http.client import HTTPConnection
from http.server import BaseHTTPRequestHandler, HTTPServer
import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import sys
import threading
import time
import uuid

report = json.loads(Path(sys.argv[1]).read_text())
work = Path(report['directory'])
config = work / 'host/modules/source.json'
registry = Path(__file__).resolve().parents[1] / 'RegistryHost'
subprocess.run(['dotnet', 'publish', str(registry), '-c', 'Release', '-m:1', '-p:NuGetAudit=false',
                '-p:IsTransformWebConfigDisabled=true',
                '-o', str(work / 'registry')], check=True)
with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    port = sock.getsockname()[1]
env = dict(os.environ, REGISTRY_TOKEN=secrets.token_hex(32))
server = subprocess.Popen(['dotnet', str(work / 'registry/RegistryHost.dll'), '--data', str(work / 'remote'),
                           '--urls', f'http://127.0.0.1:{port}'], env=env, stdout=subprocess.DEVNULL)
reached = threading.Event()
release = threading.Event()
phase = None


class Proxy(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_POST(self):
        data = self.rfile.read(int(self.headers['Content-Length']))
        proposed = json.loads(data)['Proposed']
        upstream = HTTPConnection('127.0.0.1', port, timeout=10)
        if proposed and phase == 'sent' and proposed['Entries'][0]['Delivered']:
            reached.set()
            release.wait(10)
            return
        upstream.request('POST', '/registry', data, {'Authorization': self.headers['Authorization']})
        response = upstream.getresponse()
        body = response.read()
        upstream.close()
        if proposed and phase and ((phase == 'accepted' and proposed['Entries'][-1]['Result'] is None) or
                                   (phase == 'committed' and proposed['Entries'][-1]['Result'] is not None) or
                                   (phase == 'delivered' and proposed['Entries'][0]['Delivered'])):
            reached.set()
            release.wait(10)
            return
        self.send_response(response.status)
        self.send_header('Connection', 'close')
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        self.wfile.write(body)


with HTTPServer(('127.0.0.1', 0), Proxy) as proxy:
    threading.Thread(target=proxy.serve_forever, daemon=True).start()
    endpoint = f'http://127.0.0.1:{proxy.server_port}/registry'
    base = ['dotnet', str(work / 'host/UniversalHost.dll'), str(config), endpoint]
    inbox = work / 'inbox'
    delivery = ['operator', 'deliver', str(inbox)]

    def crash(stage, args, data=''):
        global phase
        reached.clear()
        release.clear()
        phase = stage
        with subprocess.Popen(base + args, env=env, stdin=subprocess.PIPE, text=True) as proc:
            try:
                proc.stdin.write(data)
                proc.stdin.flush()
                assert reached.wait(15), stage
            finally:
                proc.kill()
                proc.wait(timeout=10)
                phase = None
                release.set()

    def invoke(request):
        return json.loads(subprocess.check_output(base + ['admin'], input=request, env=env, text=True, timeout=20))

    try:
        for attempt in range(100):
            try:
                with socket.create_connection(('127.0.0.1', port), timeout=1):
                    break
            except OSError:
                time.sleep(.1)
        for version, stage in enumerate(['accepted', 'committed'], 1):
            request = json.dumps(dict(Id=str(uuid.uuid4()), Name='OpenAccount',
                                      Arguments=json.dumps(dict(Id=stage, Currency='RUB', Owner='user')))) + '\n'
            crash(stage, ['admin'], request)
            result = invoke(request)
            assert result['Version'] == version and result['Error'] is None and invoke(request) == result
        crash('sent', delivery)
        crash('delivered', delivery)
        subprocess.run(base + delivery, check=True, env=env, timeout=20)
        assert len([p for p in inbox.iterdir() if not p.suffix]) == 2
        target = str(work / "host/modules/target.json")
        move_id = str(uuid.uuid4())
        subprocess.run(base + ["operator", "prepare", move_id, "b"], env=env, timeout=20,
                       stdout=subprocess.DEVNULL, check=True)
        successor = [base[0], base[1], target, endpoint]
        for _ in range(2):
            subprocess.run(successor + ["operator", "resume-transfer", move_id], check=True, env=env, timeout=20)
        assert json.loads(subprocess.check_output(successor + ["admin"], input=request, env=env, text=True, timeout=20)) == result
        print('Crash recovery passed at acceptance, commit, event receipt and acknowledgement.')
    finally:
        release.set()
        proxy.shutdown()
        server.terminate()
        server.wait(timeout=10)
