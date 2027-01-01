"""Build from the SDK and neutral sources alone, then exercise the published host."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import uuid

root = Path(__file__).resolve().parents[1]
work = Path(tempfile.mkdtemp(prefix='universal-'))
host = work / 'host'
packages = host / 'modules'
store = work / 'data'


def publish(name):
    project = Path('PluginFixtures', name) if name.endswith('Fixture') else Path(name)
    shutil.copytree(root / project, work / project, ignore=shutil.ignore_patterns('obj', 'bin'))
    subprocess.run(['dotnet', 'publish', str(project), '-c', 'Release', '-m:1', '-p:NuGetAudit=false',
                    '-o', str(host if name == 'UniversalHost' else work / 'output' / name)], cwd=work, check=True)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def inventory():
    return {f.name: digest(f) for f in host.iterdir() if f.is_file()}


def install(name):
    binary = name + '.dll'
    shutil.copy2(work / 'output' / name / binary, packages / binary)
    return dict(Id=name, Version='1.0.0.0', Sha256=digest(packages / binary))


def profile(name, package, node, generation, extensions=None):
    path = packages / (name + '.json')
    path.write_text(json.dumps(dict(Application=package, Tenant='demo', Instance='one',
                                    Owner=dict(Node=node, Generation=generation), Extensions=extensions)))
    return str(path)


def run(config, subject, *options, request=None, directory=store):
    args = ['dotnet', str(host / 'UniversalHost.dll'), config, str(directory), subject, *options]
    result = subprocess.run(args, input=request or '', text=True, capture_output=True, timeout=30)
    if result.returncode:
        raise RuntimeError(result.stderr)
    return json.loads(result.stdout) if result.stdout else None


def reject(config, subject, *options, expected):
    try:
        run(config, subject, *options)
    except RuntimeError as error:
        assert expected in str(error), error
        return
    raise AssertionError(f'Unexpected success for {options[0]}')


def command(name, **args):
    return json.dumps(dict(Id=str(uuid.uuid4()), Name=name, Arguments=json.dumps(args))) + '\n'


def send(config, subject, request):
    reply = run(config, subject, request=request)
    assert reply['Error'] is None, reply
    return reply


for project in ['Assemblies', 'Platform.Contracts', 'Platform.Runtime', 'Platform.Loader', 'Adapters.Execution', 'Adapters.Console']:
    shutil.copytree(root / project, work / project, ignore=shutil.ignore_patterns('obj', 'bin'))
publish('UniversalHost')
invalid = subprocess.run(['dotnet', str(host / 'UniversalHost.dll')], capture_output=True, text=True, timeout=30)
assert invalid.returncode == 2 and not invalid.stdout and invalid.stderr.startswith('Invalid arguments:'), invalid
assert len(invalid.stderr.splitlines()) == 1
before = inventory()
packages.mkdir()
publish('LedgerFixture')
ledger = install('LedgerFixture')
a = profile('source', ledger, 'a', 1)
b = profile('target', ledger, 'b', 2)
for account in ['A', 'B']:
    send(a, 'admin', command('OpenAccount', Id=account, Currency='RUB', Owner='alice'))
send(a, 'cashier', command('FundAccount', Id='A', Currency='RUB', Amount=10000))
transfer = command('Transfer', From='A', To='B', Currency='RUB', Amount=2500)
result = send(a, 'alice', transfer)
snapshot = str(work / 'backup.json')
run(a, 'operator', 'save', snapshot)
run(a, 'operator', 'restore', snapshot)
# Rehearse recovery in a separate empty directory with the pinned package.
restored = work / 'restored'
run(a, 'operator', 'restore', snapshot, directory=restored)
assert run(a, 'alice', request=transfer, directory=restored) == result
for account, expected in [('A', '7500'), ('B', '2500')]:
    query = command('GetBalance', Id=account)
    balance = run(a, 'alice', request=query, directory=restored)
    assert balance['Value'] == expected and balance['Version'] == result['Version']
    assert run(a, 'bob', request=query, directory=restored)['Error'] is not None
copy = work / 'restored.json'
run(a, 'operator', 'save', str(copy), directory=restored)
assert digest(copy) == digest(Path(snapshot))
# Exercise management commands through the published host and the on-disk v1 journal.
legacy, = [file for file in store.iterdir() if not file.suffix]
migrated = work / 'migrated.json'
reject(a, 'alice', 'migrate-v1', str(legacy), str(migrated), expected='Rejection')
assert not migrated.exists()
run(a, 'operator', 'migrate-v1', str(legacy), str(migrated))
assert digest(migrated) == digest(Path(snapshot))
reject(a, 'operator', 'migrate-v1', str(legacy), str(migrated), expected='Destination exists')
reject(a, 'operator', 'unknown', expected='Unknown management operation')
reject(a, 'operator', 'resume', result['Id'], expected='Rejection')
reject(a, 'alice', 'deliver', str(work / 'blocked'), expected='Rejection')
assert not (work / 'blocked').exists()
cancelled = str(uuid.uuid4())
run(a, 'operator', 'prepare', cancelled, 'b')
run(a, 'operator', 'cancel', cancelled)
reject(b, 'operator', 'resume-transfer', cancelled, expected='Rejection')
start = time.perf_counter()
move = run(a, 'operator', 'prepare', str(uuid.uuid4()), 'b')
receipt = work / 'move.json'
receipt.write_text(json.dumps(move))
pending = command('Transfer', From='A', To='B', Currency='RUB', Amount=1)
assert send(a, 'alice', pending)['Pending']
run(b, 'operator', 'take', str(receipt))
pause = time.perf_counter() - start
run(b, 'operator', 'resume-transfer', move['Id'])
run(b, 'operator', 'take', str(receipt))
assert send(b, 'alice', transfer) == result
assert send(b, 'alice', pending)['Version'] == 5
assert send(b, 'alice', command('GetBalance', Id='A'))['Value'] == '7499'
assert send(b, 'alice', command('GetBalance', Id='B'))['Value'] == '2501'
publish('TicketsFixture')
publish('Adapters.Extensions')
tickets = profile('tickets', install('TicketsFixture'), 'a', 1, install('Adapters.Extensions'))
request = json.loads(command('Create', Id='A'))
request['Id'] = result['Id']
assert send(tickets, 'alice', json.dumps(request))['Version'] == 1
send(tickets, 'bob', command('Assign', Id='A'))
send(tickets, 'bob', command('Close', Id='A'))
assert json.loads(send(tickets, 'bob', command('List'))['Value'])[0]['Closed']
loaded = run(tickets, 'operator', 'assemblies')
assert not any(item.startswith(('SpaceBattle.', 'Game.', 'Microsoft.AspNetCore.', 'Microsoft.IdentityModel.')) for item in loaded)
publish('BookingFixture')
booking = profile('booking', install('BookingFixture'), 'a', 1)
slot = dict(Room='A', Day='2030-05-07')
reservation = command('Reserve', **slot)
assert send(booking, 'alice', reservation)['Version'] == 1
assert send(booking, 'alice', reservation)['Version'] == 1
assert run(booking, 'bob', request=command('Cancel', **slot))['Error'] is not None
assert json.loads(send(booking, 'alice', command('MyBookings'))['Value']) == [slot]
send(booking, 'alice', command('Cancel', **slot))
assert json.loads(send(booking, 'alice', command('MyBookings'))['Value']) == []
assert before == inventory()
Path(sys.argv[1]).write_text(json.dumps(dict(before=before, after=inventory(), assemblies=loaded,
    restored_sha256=digest(copy), original_sha256=digest(Path(snapshot)),
    transfer_seconds=pause, operation=result['Id'], directory=str(work)), indent=2))
print('Verified standalone applications and transfer', work)
