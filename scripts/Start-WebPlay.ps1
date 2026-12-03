param(
    [ValidateRange(1024, 65535)][int]$Port = 5081,
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9-]{0,79}$')][string[]]$Games = @('duel'),
    [string]$FirstPassword,
    [string]$SecondPassword,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'

function New-TestPassword {
    [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(12))
}

function New-LocalPasswordHash([string]$Password) {
    $salt = [Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
    $hash = [Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2(
        $Password, $salt, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256, 32)
    [Convert]::ToBase64String([byte[]]($salt + $hash))
}

if (!$FirstPassword) { $FirstPassword = New-TestPassword }
if (!$SecondPassword) { $SecondPassword = New-TestPassword }
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $repo 'SpaceBattle/SpaceBattle.Http/SpaceBattle.Http.csproj'
$env:Server__JwtSecret = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:Server__RestoreOnStart = 'false'
$env:Server__SnapshotOnStop = 'false'
$env:Server__BattleResultsPath = Join-Path ([IO.Path]::GetTempPath()) ('spacebattle-rehearsal-' + [Guid]::NewGuid().ToString('N') + '.json')
$env:PlayerTokenIssuance__Accounts__alice__PlayerId = 'p1'
$env:PlayerTokenIssuance__Accounts__alice__PasswordHash = New-LocalPasswordHash $FirstPassword
$env:PlayerTokenIssuance__Accounts__bob__PlayerId = 'p2'
$env:PlayerTokenIssuance__Accounts__bob__PasswordHash = New-LocalPasswordHash $SecondPassword

foreach ($pilot in 'p1', 'p2') {
    [Environment]::SetEnvironmentVariable("Server__Players__${pilot}__Commands__0", 'FleetOrder')
    [Environment]::SetEnvironmentVariable("Server__Players__${pilot}__Items__0", '*')
    for ($i = 0; $i -lt $Games.Length; $i++) {
        [Environment]::SetEnvironmentVariable("PlayerTokenIssuance__GamesByPlayer__${pilot}__${i}", $Games[$i])
    }
}

Write-Host "Локальный клиент http://127.0.0.1:$Port/play/"
Write-Host "Партии $($Games -join ', ')"
Write-Host "alice · p1 · $FirstPassword"
Write-Host "bob · p2 · $SecondPassword"
$arguments = @('run', '-c', 'Release', '--project', $project, '--no-launch-profile')
if ($NoBuild) { $arguments += '--no-build' }
dotnet @arguments -- --urls "http://127.0.0.1:$Port"
exit $LASTEXITCODE
