# 8. Запуск, проверка и диагностика

Команды выполняются из корня репозитория в PowerShell 7. Для сборки нужен .NET SDK 10. Для штатного исполнения ботов серверу нужен Docker с Linux-контейнерами. Этот пример запускает двух игроков полностью через HTTP API SpaceBattle. [Проект HTTP](../../SpaceBattle/SpaceBattle.Http/SpaceBattle.Http.csproj) · [Программы](../10-player-programs.md)

## 1. Собрать решение и пакеты

```powershell
dotnet --list-sdks
dotnet build SpaceBattle/SpaceBattle.slnx -c Release
dotnet build SpaceBattle/Plugins/PluginLibraries.slnx -c Release
```

Сборка хоста и сборка библиотек пресета имеют разные точки входа. На сервере должны быть доступны файлы DLL и их зависимости. Скрипт ниже рассчитывает абсолютные пути к результатам сборки. Он устанавливает локальную конфигурацию стенда в процессе PowerShell. Закрытие терминала сбрасывает эти переменные.

## 2. Задать пакеты и учётные записи

```powershell
$pluginsDir = (Resolve-Path SpaceBattle/Plugins).Path
$packages = @{
    'battle-v1' = 'BattleRulesPlugin'
    'battle-presentation-v1' = 'BattlePresentationPlugin'
    'movement-v1' = 'MovementPlugin'
    'single-step-v1' = 'SingleStepPathsPlugin'
    'rotation-v1' = 'RotationPlugin'
    'shooting-v1' = 'ShootingPlugin'
    'refuel-v1' = 'RefuelPlugin'
    'damage-v1' = 'DamagePlugin'
    'collisions-v1' = 'CollisionPlugin'
    'battle-limits-v1' = 'BattleLimitsPlugin'
    'starting-fleet-v1' = 'StartingFleetPlugin'
}
foreach ($package in $packages.GetEnumerator()) {
    $project = $package.Value
    $path = (Resolve-Path "$pluginsDir/$project/bin/Release/net10.0/$project.dll").Path
    Set-Item "Env:Server__GamePlugins__Packages__$($package.Key)" $path
}
$env:Server__GamePlugins__SharedAssemblies__BattleContracts = (
    Resolve-Path "$pluginsDir/BattleContracts/bin/Release/net10.0/BattleContracts.dll"
).Path
$env:Server__HostPlugins__Programs = (
    Resolve-Path "$pluginsDir/AutomaticProgramBattleHost/bin/Release/net10.0/AutomaticProgramBattleHost.dll"
).Path
$env:PlayerPrograms__Automatic__Only = 'true'
$env:Server__Jwt__Secret = [Convert]::ToBase64String(
    [Security.Cryptography.RandomNumberGenerator]::GetBytes(32)
)
$env:Server__Snapshots__SnapshotOnStop = 'false'
$env:Server__Snapshots__RestoreOnStart = 'false'

function New-BattlePasswordHash([string]$Password) {
    $salt = [Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
    $hash = [Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2(
        $Password, $salt, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256, 32
    )
    [Convert]::ToBase64String([byte[]]($salt + $hash))
}
$env:PlayerTokenIssuance__Accounts__alice__PlayerId = 'p1'
$env:PlayerTokenIssuance__Accounts__alice__PasswordHash = New-BattlePasswordHash 'local-alice'
$env:PlayerTokenIssuance__Accounts__bob__PlayerId = 'p2'
$env:PlayerTokenIssuance__Accounts__bob__PasswordHash = New-BattlePasswordHash 'local-bob'
$env:PlayerTokenIssuance__GamesByPlayer__p1__0 = 'duel'
$env:PlayerTokenIssuance__GamesByPlayer__p2__0 = 'duel'

docker pull python:3.12-alpine
python scripts/publish_spacebattle.py artifacts/host5000 full
Set-Location artifacts/host5000
dotnet exec --runtimeconfig SpaceBattle.Http.runtimeconfig.json --additional-deps SpaceBattle.Http.deps.json UniversalHost.dll --serve modules/server.json --urls http://127.0.0.1:5000
```

`automatic-program-battle-v1` появляется в каталоге из регистрации `AutomaticProgramBattleHost.dll`. Назначать тому же ID отдельный путь в `Server:GamePlugins:Packages` не требуется. Идентификатор `duel` отличается от штатной пустой игры `demo` из конфигурации. Это позволяет создать лобби и стартовать с согласованным набором пакетов. Тестовые пароли относятся к локальному примеру. [Загрузка модулей](../../SpaceBattle/SpaceBattle.Http/Extensions/HttpHostModules.cs) · [Каталог пакетов](../../SpaceBattle/Plugins/RuleLibraryHost/GamePluginLoader.cs) · [Проверка пароля](../../SpaceBattle/Plugins/PlayerTokenHost/ConfiguredPlayerCredentialVerifier.cs)

## 3. Сыграть дуэль через API

Откройте второй PowerShell из корня репозитория. Сценарий загружает одинаковую короткую Python-программу обоим игрокам. Она стреляет, пока сервер сообщает о боезапасе, а дальше пропускает ход. Обе стороны имеют свои токены и две отдельные записи программ.

```powershell
$api = 'http://127.0.0.1:5000'
$lobby = "$api/games/duel/rules"

function New-BattleHeaders([string]$Login, [string]$Password) {
    $body = @{ login = $Login; password = $Password; game = 'duel' } | ConvertTo-Json
    $issued = Invoke-RestMethod -Uri "$api/auth/player-token" -Method Post `
        -ContentType 'application/json' -Body $body
    @{ Authorization = "Bearer $($issued.accessToken)" }
}

$p1 = New-BattleHeaders 'alice' 'local-alice'
$p2 = New-BattleHeaders 'bob' 'local-bob'
$source = @'
import json
import sys

turn = json.load(sys.stdin)
ship = next((item for item in turn.get("ships", []) if (item.get("ammo") or 0) > 0), None)
print(json.dumps({"id": ship["id"], "action": "Shooting"} if ship else None))
'@

foreach ($headers in @($p1, $p2)) {
    Invoke-RestMethod -Uri "$api/players/me/program/python" -Method Put -Headers $headers `
        -ContentType 'text/plain; charset=utf-8' -Body $source
    Invoke-RestMethod -Uri "$api/players/me/program" -Headers $headers
}

Invoke-RestMethod -Uri "$lobby/lobby" -Method Post -Headers $p1 `
    -ContentType 'application/json' -Body '["p1","p2"]'

$rules = Get-Content SpaceBattle/Plugins/Presets/StandardBattle.json -Raw | ConvertFrom-Json -AsHashtable
$rules.plugins += 'automatic-program-battle-v1'
$rules.parameters = @{
    'Programs.Automatic' = $true
    'Fleet.Starting' = @{ fleets = @{ p1 = @('fighter'); p2 = @('fighter') } }
    'Battle.Limits' = @{ battleRounds = 30; projectileRounds = 10 }
}

$proposal = Invoke-RestMethod -Uri $lobby -Method Put -Headers $p1 `
    -ContentType 'application/json' -Body ($rules | ConvertTo-Json -Depth 10)
$revision = $proposal.revision
Invoke-RestMethod -Uri "$lobby/$revision/confirm" -Method Post -Headers $p1
Invoke-RestMethod -Uri "$lobby/$revision/confirm" -Method Post -Headers $p2
Invoke-RestMethod -Uri "$lobby/$revision/start" -Method Post -Headers $p1

Invoke-RestMethod -Uri "$api/games/duel/state" -Headers $p1 | ConvertTo-Json -Depth 10
Invoke-RestMethod -Uri "$api/games/duel/result" -Headers $p1 | ConvertTo-Json -Depth 10
```

Повторяйте чтение `result`, пока не появится признак завершения. Пропущенные ходы и взаимные выстрелы допускают разные исходы. Для повторения примера после перезапуска можно использовать тот же ID, поскольку в данном профиле отключено восстановление и архив не подключён. Для наблюдения через браузер используйте клиент, передающий в лобби этот актуальный состав пакетов. [Пресет](../../SpaceBattle/Plugins/Presets/StandardBattle.json) · [Жизненный цикл автоматической партии](../../SpaceBattle/SpaceBattle.Tests/Tests/StartingFleetHttpTests.AutomaticPrograms.cs)

## Диагностика

| Наблюдение | Где проверить |
| --- | --- |
| HTTP-хост не собирается | Версию SDK, `dotnet --list-sdks`, сборку `SpaceBattle.slnx` |
| Каталог пуст или DLL не загружается | `Server:GamePlugins:Packages`, абсолютные пути, `BattleContracts.dll` в `SharedAssemblies` |
| Каталог знает пакет, а предложение отклонено | Порядок и обязательность зависимостей, конфликт одинаковых поставщиков, опубликованные действия |
| Подтверждение или старт вернули `409` | Актуальность ревизии, подтверждения обоих участников, наличие обеих программ, стартовые требования |
| В лобби нет действий из набора | Поле `plugins` в запросе и `availableActions` после фильтрации |
| Ход программы пропущен | Журнал сервера, доступность Docker, образ, предел хода, валидность stdout |
| У игры нет проекции | Пакет `battle-presentation-v1`, токен для нужного `gameId`, состояние хоста и архив |
| Перенос прерывается | Совместимость двух серверов, сертификат назначения, доступ к DLL, общий ключ, дубликат `gameId` |
| Остановка по API отклонена | Токен именно остановки, не короче 32 символов, HTTPS вне loopback |
| Требуется прогнать тест без Docker | Интеграционный тест с подставным `IPlayerProgramLanguage` |

## Проверки и покрытие

На Windows тесты файлового журнала и снимков используют `File.Replace` с сохранением метаданных исходного файла. Если ограниченная среда возвращает `UnauthorizedAccessException` при переносе ACL, повторите проверку в отдельной копии с правами Windows, достаточными для этой операции. Перемещение папки временных файлов само по себе этого права не меняет. [File.Replace](https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace)

CI объединяет OpenCover полного прогона на Linux с проверкой записи файла учётной записи на Windows. Тест исполняет обе реализационные ветки создания файла в их штатных средах. Перед объединением пути к исходникам Windows приводятся к путям Linux-копии, а данные посещения веток сохраняются. [Конфигурация CI](../../.github/workflows/ci.yml)

```powershell
dotnet test SpaceBattle/SpaceBattle.slnx -c Release
dotnet test SpaceBattle/SpaceBattle.slnx -c Release --collect:"XPlat Code Coverage"
```

Основной набор — `SpaceBattle.Tests`. `SpaceBattle.PluginTests` собирает плагины в отдельные DLL и проверяет их подключение к хосту, взаимодействие и восстановление. CI собирает решение, проверяет оба тестовых проекта, объединяет OpenCover и публикует Cobertura-сводку. Процент из отчёта относится к конкретному запуску CI и зависит от измеряемого набора. [CI](../../.github/workflows/ci.yml) · [PluginTests](../../SpaceBattle/SpaceBattle.PluginTests/PluginComposedBattleHttpTests.cs)

## Повтор восстановления набора игр

При сбое активации `GameSnapshotService.Restore` ждёт все начатые операции. Затем он останавливает успешно активированные этой попыткой хосты, приостанавливает механики на их игровых потоках, ждёт очистку и убирает регистрации. После успешной компенсации повторите восстановление исходного набора. При ошибке очистки изучите обе причины в `AggregateException`.

Компенсация относится к регистрации игр. Успешно запущенная игра может быть видна до отказа другой игры. Внешние эффекты не откатываются. [Регрессионные тесты](../../SpaceBattle/SpaceBattle.Tests/Tests/SnapshotRestoreRecoveryTests.cs)
