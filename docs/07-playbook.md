# 07. Рецепты

Для запуска штатного боя опубликуйте игровые DLL и передайте JSON-шаблон в лобби. [Сборка партии из DLL](19-plugin-composed-battle.md).

## 0. Правила работы

- Не коммитить, не пушить и не переключать ветки без явной просьбы. Эксперименты, сборку и тесты делать в отдельной копии (`git worktree add ../wt <ветка>` или клон).
- Работаем по-русски; недостающие вводные уточняем, а не придумываем.
- Утверждение «работает» подтверждается запуском тестов с итогом (сколько прошло и упало).
- Изменения оформляем по [05-conventions-and-ci.md](05-conventions-and-ci.md) §3: Conventional Commits, без удалённых строк в PR, стек перебазируем при правке нижней ветки.

## 1. Запустить HTTP-сервер

Проект `SpaceBattle.Http` входит в решение ветки `main`.

```bash
cd SpaceBattle
export Server__Jwt__Secret="замените-на-секрет-не-короче-32-байт-0000"
export Server__Authorization__Players__p1__Commands__0=CreateItem
export Server__Authorization__Players__p1__Items__0='*'
dotnet run --project SpaceBattle.Http -- --urls http://localhost:5000
```

Настройки — секция `Server` в `SpaceBattle.Http/appsettings.json` (переопределяются переменными окружения вида `Server__Threads__ThreadCount`):

| Параметр | Значение по умолчанию | Смысл |
|---|---|---|
| `Threads:ThreadCount` | 2 | число серверных потоков |
| `Queues:InboxCapacity` | 1024 | размер входящего ящика потока; также буфера переноса |
| `Placement:RingReplicas` | 64 | виртуальных узлов на поток в кольце |
| `Scheduling:QuantumMilliseconds` | 10 | квант времени игры |
| `Queues:PriorityQueues` | true | приоритетные очереди вместо обычных |
| `Placement:LoadTolerance` | не задан | включает ограничение нагрузки (`bounded-load-routing`), допуск, например `0.25` |
| `Placement:LoadProbes` | 16 | число попыток подбора потока при ограничении нагрузки |
| `World:Games` | `["demo"]` | игры, запускаемые при старте |
| `Authorization:AllowedCommands` | `["CreateItem","FleetOrder"]` | белый список команд |
| `Authorization:CommandTargets` | `{"CreateItem":"id","FleetOrder":"id"}` | команда → имя поля `args` с id целевого предмета |
| `Authorization:Players` | `{}` | `{ "p1": { "Commands": ["CreateItem"], "Items": ["*"] } }` |
| `Authorization:CommandAccessRules` | `{}` | команда → список правил доступа (`existing-owner`, `new-owner`, свои) |
| `World:ItemKinds` | `{"Ship":["Fuel","Owner"]}` | вид → свойства для снимка |
| `Snapshots:SnapshotOnStop`, `Snapshots:RestoreOnStart` | true | снимок при остановке и восстановление при старте |
| `Snapshots:SnapshotPath` | `data/server-snapshot.json` | файл снимка |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:Secret` | `SpaceBattle`, `Players`, пусто | параметры JWT; секрет не короче 32 байт |

## 2. Получить токен игрока и отправить сообщение

### Получить токены двух игроков через HTTP

`POST /auth/player-token` принимает JSON с полями `login`, `password` и `game`. При успехе сервер возвращает `accessToken`, `tokenType = "Bearer"` и `expiresIn = 300`. При неполном или некорректном запросе возвращается `400`, при неверных учётных данных — `401`, при отсутствии доступа к партии — `403`. Получить токен можно до создания лобби.

Для локального запуска задайте две учётные записи, список доступных им партий и игровые права. Формат `PasswordHash` — Base64 от 16 байт случайной соли и 32 байт PBKDF2-HMAC-SHA256 с 600 000 итераций. Пример ниже запускается в PowerShell 7.4+ из корня репозитория. Введите разные тестовые пароли для Alice и Bob.

```powershell
function New-LocalPasswordHash([string]$Password) {
    $salt = [System.Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
    $sha256 = [System.Security.Cryptography.HashAlgorithmName]::SHA256
    $hash = [System.Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($Password, $salt, 600000, $sha256, 32)
    [Convert]::ToBase64String([byte[]]($salt + $hash))
}

$env:Server__Jwt__Secret = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:Server__Snapshots__RestoreOnStart = 'false'
$env:Server__Snapshots__SnapshotOnStop = 'false'

$env:PlayerTokenIssuance__Accounts__alice__PlayerId = 'p1'
$env:PlayerTokenIssuance__Accounts__alice__PasswordHash = New-LocalPasswordHash (Read-Host 'Пароль Alice' -MaskInput)
$env:PlayerTokenIssuance__Accounts__bob__PlayerId = 'p2'
$env:PlayerTokenIssuance__Accounts__bob__PasswordHash = New-LocalPasswordHash (Read-Host 'Пароль Bob' -MaskInput)
$env:PlayerTokenIssuance__GamesByPlayer__p1__0 = 'local-jwt'
$env:PlayerTokenIssuance__GamesByPlayer__p2__0 = 'local-jwt'

$ships = @{ p1 = 's1'; p2 = 's2' }
foreach ($player in $ships.Keys) {
    [Environment]::SetEnvironmentVariable("Server__Authorization__Players__${player}__Commands__0", 'CreateItem')
    [Environment]::SetEnvironmentVariable("Server__Authorization__Players__${player}__Commands__1", 'FleetOrder')
    [Environment]::SetEnvironmentVariable("Server__Authorization__Players__${player}__Items__0", $ships[$player])
}

dotnet run --project ./SpaceBattle/SpaceBattle.Http --no-launch-profile -- --urls http://127.0.0.1:5000
```

Во второй консоли PowerShell введите те же пароли. Получите токены, создайте лобби, запустите партию и отправьте приказ.

```powershell
$base = 'http://127.0.0.1:5000'
$game = 'local-jwt'
$rules = "/games/$game/rules"

function Send-Json($Method, $Path, $Value, $Headers = @{}) {
    Invoke-RestMethod -Method $Method -Uri "$base$Path" -Headers $Headers -ContentType 'application/json' `
        -Body (ConvertTo-Json -InputObject $Value -Depth 8 -Compress)
}

$alice = Send-Json Post /auth/player-token @{
    login = 'alice'; password = (Read-Host 'Пароль Alice' -MaskInput); game = $game
}
$bob = Send-Json Post /auth/player-token @{
    login = 'bob'; password = (Read-Host 'Пароль Bob' -MaskInput); game = $game
}
$first = @{ Authorization = "Bearer $($alice.accessToken)" }
$second = @{ Authorization = "Bearer $($bob.accessToken)" }

Send-Json Post "$rules/lobby" @('p1', 'p2') $first
$proposal = Send-Json Put $rules @{ parameters = @{ 'objects.Ship' = @{ turnSteps = 2 } } } $first
$version = "$base$rules/$($proposal.revision)"
Invoke-RestMethod -Method Post -Uri "$version/confirm" -Headers $first
Invoke-RestMethod -Method Post -Uri "$version/confirm" -Headers $second
Invoke-RestMethod -Method Post -Uri "$version/start" -Headers $first

function New-ShipMessage($Id, $Owner) {
    @{
        gameId = $game; command = 'CreateItem'
        args = @{
            id = $Id; kind = 'Ship'
            properties = @{
                Owner = @{ type = 'string'; value = $Owner }
                Position = @{ type = 'vector'; value = @(0, 0) }
                Direction = @{ type = 'angle'; value = 0 }
            }
        }
    }
}

Send-Json Post /messages (New-ShipMessage 's1' 'p1') $first
Send-Json Post /messages (New-ShipMessage 's2' 'p2') $second
Send-Json Post /messages @{ gameId = $game; command = 'FleetOrder'; args = @{ id = 's1'; action = 'Rotation' } } $first
```

Допуск к выдаче задаётся в `PlayerTokenIssuance:GamesByPlayer` по идентификатору игрока. Права команд и предметов задаются отдельно в `Server:Authorization:Players`. `Jwt:Issuer` и `Jwt:Audience` можно оставить штатными. После истечения срока запросите новый токен тем же способом.

<details>
<summary>Исторический пример для версии до HTTP-выдачи</summary>

Токен — JWT HS256 с `iss`/`aud` из настроек, обязательным сроком (`exp`) и утверждениями: `sub` (игрок), `game` (игра), необязательно `permission = transfer`. Сервиса выдачи токенов в проекте нет; для проверки токен можно создать так:

```csharp
var handler = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler();
var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(secret));
var token = handler.CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor {
    Issuer = "SpaceBattle", Audience = "Players",
    Expires = DateTime.UtcNow.AddHours(1),
    Subject = new System.Security.Claims.ClaimsIdentity(new[] {
        new System.Security.Claims.Claim("sub", "p1"),
        new System.Security.Claims.Claim("game", "demo") }),
    SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, "HS256") });
```

Запрос:
```bash
curl -X POST http://localhost:5000/messages \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"gameId":"demo","command":"CreateItem","args":{"kind":"Ship","id":"s1","properties":{"Fuel":{"type":"int","value":10},"Owner":{"type":"string","value":"p1"}}}}'
```
</details>

Ответ `202` значит «принято в очередь игры», а не «выполнено». Чтобы команда прошла, она должна быть в `AllowedCommands`, у игрока в `Players.<id>.Commands`, а в `CommandTargets` — иметь поле с id предмета. Коды ошибок — [03-modules.md](03-modules.md) §3.18.

Для явного задания начального состояния нового корабля используйте такой блок `args.properties` в `CreateItem`:

```json
{
  "Fuel": { "type": "int", "value": 10 },
  "Owner": { "type": "string", "value": "p1" },
  "Destroyed": { "type": "bool", "value": false }
}
```

## 3. Собрать сервер в тесте или приложении

```csharp
var profile = new ServerOptionsBuilder()
    .Configure(o => o.Threads.ThreadCount = 2)
    .Configure(o => o.World.Games = ["demo"])
    .Configure(o => o.Authorization.AllowedCommands = ["Echo"])
    .Configure(o => o.ModuleSettings = new JwtOptions
    {
        Secret = Environment.GetEnvironmentVariable("Server__Jwt__Secret")
    }.AsSettings(o.ModuleSettings))
    .Build();
await using var workers = new WorkerHostBuilder(profile.Threads.ThreadCount, profile.Queues.InboxCapacity,
    profile.Placement.RingReplicas).Build();
var bridge = new SharedWorkerExtension(new WorkerAccess(workers));
var app = ServerComposition.Create(bridge,
    profile,
    snapshots: new MemorySnapshotStore(new ConcurrentDictionary<string, string>()),
    configureCommands: () => Ioc.Resolve<App.ICommand>("IoC.Register",
        MessageDependencies.CommandKey("Echo"), (Func<object[], object>)(args => new MyEchoCommand((IMessage)args[0]))).Execute(),
    log: null, modules: [bridge], input: GameInputFacade.Default, snapshotWriter: null,
    defaultValidator: settings => JwtServerComposition.CreateValidator(new JwtValidatorFactory(), settings));
await app.Start();
// ... работа ...
await app.Stop();
```

`ServerComposition.Create` сам регистрирует всё нужное. Команды протокола приложение добавляет в `configureCommands` (он вызывается до регистрации прав и политики ошибок).

## 4. Добавить новую команду игры (по образцу движения)

1. `Interfaces/IFoo.cs` — интерфейс-представление: **только свойства**, не generic. Внедряемые зависимости (фабрики, хранилище) — тоже свойства.
2. `Commands/FooCommand.cs` — `public class FooCommand(IFoo foo) : ICommand` (один параметр, имя оканчивается на `Command`); без `Ioc` и без `for`/`while`.
3. `Config/Foo.config` — ключи шагов, например `Commands.SpaceBattle_Lib_FooCommand` (константа — `GeneratedNames.CommandDependency(typeof(FooCommand))`). Файл копируется в вывод автоматически.
4. Если нужны подставляемые зависимости — `Dependencies/FooDependencies.cs` с `Dependency(typeof(IFoo), nameof(IFoo.X), "<ключ IoC>")`.
5. Тест `Tests/FooTests.cs`: конструктор поднимает скоуп и регистрирует `InitCommand → Scope.Create/Set → CodeGeneration → GeneratedStrategies(typeof(FooCommand).Assembly, deps) → Macro → ActionComposition → ActionConfigurations(dir)`; вызов — `Commands.Action`, `"Foo"`, `item`. Проверить: успех, повторный `Execute`, отсутствие свойства (`KeyNotFoundException`, предмет не изменён), крайние значения.
6. Чтобы команда принималась по HTTP: зарегистрировать `Messages.Command.Foo` (создаёт команду из `IMessage`), добавить `Foo` в `AllowedCommands`, `CommandTargets`, права игрока.

### Запустить движение через очередь игры

В согласованном бою отправьте `FleetOrder` с действием `Movement` для одного шага. Для движения на каждом тике используйте `StartMovement`, для остановки — `StopMovement`. Оба приказа проходят обычную проверку прав. Длительное движение заканчивается при неудачном шаге, например когда кончилось топливо.

```csharp
// В скоупе игры на потоке-владельце очереди.
var movement = Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, item);
game.Post(movement.Start);
```

Новый вариант шага можно собрать в правилах игры из существующих команд. Записывайте физическое перемещение через генерируемый `IMoving.Position`. Тик увидит траекторию и через адаптер производного интерфейса, зарегистрированный при установке правил. Для автоматического движения нового вида объектов зарегистрируйте в DI `WorldMovementRule` с именем действия, предикатом и при необходимости обработчиком исчерпанного повтора. Тик выбирает первое подходящее правило. Без обработчика автоматическое правило, которое всё ещё подходит объекту, снова проверяется на следующем тике. Дополнительную проверку столкновения можно зарегистрировать как `Func<WorldCollisionFrame, ICommand>`.

## 5. Команда над двумя предметами (по образцу дозаправки / урона)

1. Два интерфейса (`IXxxTarget`, `IXxxSource`), команда `XxxCommand(target, source)`.
2. Адаптеры: `RegisterIoCDependencyGeneratedStrategiesWithAdapters([asm], [typeof(IXxxTarget), typeof(IXxxSource)], deps)`.
3. `RegisterIoCDependencyXxxContextCommand(depKey, targetRole, sourceRole)` по образцу `RegisterIoCDependencyRefuelContextCommand`.
4. `Config/Xxx.config` = `Context.Xxx`, вызов — `Commands.ContextAction`.

Для собственной команды достаточно создать регистрацию в пакете и выполнить её в нужной области IoC после подключения адаптеров.

```csharp
var registration = ContextCommandRegistration.ForPair<IXxxTarget, IXxxSource>(
    "Context.Xxx", "Target", "Source",
    (target, source) => new XxxCommand(target, source));
registration.Execute();
```

Создание регистрации проверяет имена и фабрику. Вызов `Execute()` регистрирует стратегию. При разрешении `Context.Xxx` стратегия принимает один `ICommandContext`, получает объекты по именам ролей и разрешает адаптеры в текущей области. Фабрика получает сначала цель, затем источник. Она возвращает команду без её исполнения. Отсутствие роли прерывает сборку. Проверки доступа к игровому приказу выполняются до этой операции.

Для чтения файлов из пакета используйте `input.ReadDocumentFile(path)`, где `input` реализует `IGameInputFacade`. Если расширение известно, используется зарегистрированный читатель. Для неизвестного расширения применяется стандартный формат фасада. Ошибка известного читателя передаётся вызывающей стороне без повторной попытки в другом формате. Пример — `StartingFleetCatalog.Load`.

## 6. Новый вид предмета и новый тип значения в снимке

Для описания вида используйте JSON из `Config/ItemKinds`. Там определяются начальные значения, обязательные поля и поля снимка. [Формат и взаимодействие с шаблонами флотилий](11-item-kind-definitions.md)

- Вид: `new RegisterIoCDependencyItemKind("Ship", ["Fuel", "Owner"]).Execute()` или `ServerOptions.World.ItemKinds`. В снимок попадут только перечисленные свойства.
- Тип значения: `new RegisterIoCDependencyValueType<T>("тег", value => JsonNode, node => T).Execute()`. Тип без регистрации при снимке → `NotSupportedException`.
- Новый вид команды в снимке: класс `: ICommandSerializer` (`Tag`, `Handles`, `Write`, `Read`) и добавление в список `Serialization.CommandSerializers`.

## 7. Новое состояние сервера

Наследуйте `OpenServerState` (открытое состояние с общей остановкой) или `ServerStateBase` и реализуйте `IsRunning`, `Start`, `AddThread`, `Stop`. Переход — через `IServerContext.Become(...)` из соседнего состояния. Правила переходов живут в классах состояний, а не в `Server`.

## 8. Новая регистрация IoC

В `SpaceBattle.Lib` создайте `Registration/RegisterIoCDependencyXxx : ICommand` и вызовите `IoCRegistrar.Register(Key, strategy)` из `Execute()`. Общий метод регистрирует стратегию в текущем скоупе. Ключ храните в `Dependencies/XxxDependencies.cs`. Стратегия проверяет число и типы аргументов и выдаёт `ArgumentException` при неверном вызове. В тесте регистрации проверьте разрешение ключа, неверные аргументы и поведение в нужном скоупе.

## 9. Перестроить стек PR после правки нижней ветки

```bash
git branch backup/<имя>-before <ветка>            # резервная ссылка
git rebase --onto <новая-основа> <старая-основа> <ветка>
# повторить для каждой ветки выше, подставляя перебазированную основу
git push --force-with-lease origin <ветка>
```
Конфликт при перебазировании: взять версию основы (`git checkout --ours`, в rebase «ours» = основа), вернуть собственные правки ветки, `git add`, `git rebase --continue`. После каждого шага проверять `git diff --numstat <основа> HEAD | awk '$2>0'` — удалённых строк быть не должно.

## 10. Посмотреть, что принесла ветка

```bash
git fetch --all --prune
git log --graph --oneline --simplify-by-decoration --remotes=origin
git diff --name-status origin/main origin/feature/<имя> -- SpaceBattle
git merge-base --is-ancestor origin/A origin/B && echo "A ⊂ B"
git log origin/B --not origin/A --oneline        # есть в B, нет в A
```

## 11. Согласовать правила партии

Правило действия задаёт имя и упорядоченную последовательность шагов. Например, для выбранной партии «АварийныйПрыжок» может состоять из штатного перемещения и шага из будущего модуля.

```json
{
  "actions": {
    "АварийныйПрыжок": ["Commands.SpaceBattle_Lib_MoveCommand", "Mods.Warp"]
  },
  "parameters": {
    "objects.Ship": { "speed": 3, "turnSteps": 2 },
    "objects.Probe": { "turnSteps": 1 },
    "commands.Mods.Warp": { "distance": 8 },
    "Shooting.Projectile": { "speed": 8, "damage": 4 }
  }
}
```

`objects.Ship.speed` задаёт постоянную скорость предметов вида `Ship`. Допустимо целое число от 0 до 2147483647. Смещение вычисляется по текущему направлению и округляется по правилам сетки. Прежний ключ `Ship.Speed` используется, если в `objects.Ship` не указано поле `speed`.

`turnSteps` задаёт угол одного поворота в шагах по 45°. В примере поворот корабля меняет направление на 90°, а поворот зонда на 45°. В другом виде можно использовать те же поля, указав его `Kind` в имени `objects.<вид>`. Неизвестное поле объекта возвращает HTTP 400 при предложении правил.

Поля задаёт серверная схема `Config/ObjectRules.json`. Чтобы открыть ещё одно читаемое свойство адаптера, добавьте запись с `view`, `property` и `type`. Необязательный `min` задаёт нижнюю границу целочисленного входа. Схема по умолчанию копируется вместе со сборкой. Другой файл можно указать через настройку хоста `GameRules:ObjectSchema`.

`commands.Mods.Warp` передаёт параметры будущему шагу `Mods.Warp`. Форму и допустимые значения определяет модуль этого шага. Неизвестные параметры сохраняются вместе с согласованными правилами. Когда появится фабрика, она прочитает их при построении команды. В примере с `distance` предполагается, что фабрика поддерживает именно такое поле.

В предложении можно передать только `parameters`, только `actions` или оба раздела. Прежний плоский формат списка действий также принимается. Каждое предложение заменяет весь набор. Изменение скорости требует нового подтверждения от каждого участника. Согласованные значения восстанавливаются из снимка вместе с действиями.

`Shooting.Projectile` задаёт скорость и урон создаваемых снарядов. Оба значения — целые неотрицательные числа. При выстреле `ShootCommand` получает их через свойства `IShooting.ProjectileSpeed` и `IShooting.ProjectileDamage`. Боезапас, позицию и направление команда по-прежнему получает от стреляющего объекта.

Для параметров другого класса модуль может зарегистрировать через DI `GameClassParameter<TSettings>` как `IGameRuleParameter`. Регистрация задаёт публичное имя параметра, чистую функцию чтения и проверки JSON, а также действие, подключающее типизированные настройки в текущем скоупе игры. В качестве `TSettings` можно указать узкий интерфейс потребителя. Код клиента зависит только от его свойств. На этапе предложения фабрика настроек проверяет данные без изменения игрового состояния. При старте или восстановлении устанавливается принятая версия.

Каждый запрос использует Bearer JWT участника с идентификатором этой игры. Последовательность для новой партии `match`:

1. Участник отправляет `POST /games/match/rules/lobby` с JSON-массивом идентификаторов, например `["p1","p2"]`. Состав фиксируется при создании.
2. Любой участник отправляет весь набор правил через `PUT /games/match/rules`. Ответ содержит номер версии `revision`. Новое предложение сбрасывает все подтверждения.
3. Участники читают предложение через `GET /games/match/rules`. Каждый подтверждает одну версию запросом `POST /games/match/rules/{revision}/confirm`.
4. После подтверждения всеми участниками любой из них вызывает `POST /games/match/rules/{revision}/start`. Повторный старт той же версии возвращает уже созданную игру. Последующие изменения правил отклоняются.

Имена команд можно согласовать заранее. Приложение подключает реализацию шага под тем же именем через `RegisterIoCDependencyRuleCommand`. Конфигурация определяет порядок, а контракт реализации определяет входные данные, изменения состояния и допустимые ошибки. Композиция сначала разрешает все шаги. При отсутствующей реализации сообщает её имя. Если исключение возникло уже в `Execute`, предыдущие шаги могли изменить состояние.

Предложения и подтверждения до старта хранятся в памяти. Снимок запущенной партии содержит согласованный набор имён и шагов. При восстановлении сервер заново связывает их с реализациями в скоупе игры. Для вызова действия через игровой HTTP-протокол применяется существующая регистрация обработчика сообщения и его прав (§4).

Для команд зарегистрируйте результат `RegisterIoCDependencyRuleCommand.For<TInput, TTarget, TSettings>(name, adapt, factory, read, defaults)` через `AddShared`. Хост подключит и фабрику, и проверку её настроек. Фабрики с одним аргументом `IRuleCommandFactory<TTarget>` по-прежнему регистрируются через перегрузку без настроек.

## 12. Сформировать флотилии и отправить приказ

### Стартовые флотилии из шаблонов

Чтобы сервер сам сформировал флотилии, добавьте `Fleet.Starting` в `parameters` запроса `PUT /games/match/rules`:

```json
{
  "parameters": {
    "Fleet.Starting": {
      "fleets": { "p1": ["fighter", "tanker"], "p2": ["fighter", "fighter"] },
      "initial": { "fighter": { "Fuel": 15, "Ammo": 3 }, "tanker": { "FuelReserve": 80 } }
    },
    "objects.Ship": { "speed": 3, "turnSteps": 2 }
  }
}
```

Ключи `fleets` должны совпадать с двумя участниками лобби. Допускаются повторы шаблона. Во флотилии должно быть от одного до `maxSize` объектов и хотя бы один объект вида из `Server:BattleShipKinds`. Для `initial` разрешены свойства из `adjustable` выбранного шаблона, обработчик выбирается по типу свойства. Штатный обработчик `int` проверяет диапазон. Значения применяются ко всем экземплярам этого шаблона в партии. `objects.Ship` задаёт скорость и угол поворота через обычные игровые адаптеры. [Подключение другого типа](15-game-rule-extensions.md)

Оба участника подтверждают эту версию правил. При старте сервер размещает объекты и назначает ID `fleet-<номер участника>-<номер объекта>` по порядку лобби и списков, начиная с 1. В примере с лобби `["p1","p2"]` заправщик `p1` получит ID `fleet-1-2`. Состав сохраняется со снимком, а команды добавления объектов игроком отклоняются после запуска.

Каталог поставляется с сервером. Для своего файла задайте `GameRules:FleetCatalog`. `spawns` задаёт для двух сторон `x`, `y`, шаг по оси `y` и направление в шагах по 45°. Для нового вида добавьте JSON-шаблон с его `kind` и `properties` в формате кодека снимка. Шаблоны одного вида должны перечислять одинаковый набор свойств. `Owner`, `Id`, `Kind` внутри свойств, `Position`, `Direction` и `Destroyed` задаёт сервер. Для восстановления используйте тот же каталог.

### Ручное создание для партий без `Fleet.Starting`

Массив `["p1","p2"]` при создании лобби задаёт участников. После подтверждения правил при старте сервер создаёт область для флотилии каждого участника и выдаёт права в её пределах. Состав определяется свойством `Owner` предметов. Для добавления двух кораблей во флотилию `p1` отправьте два `CreateItem` с разными `id`, видом `Ship` и `properties.Owner = {"type":"string","value":"p1"}`. Проверка создания сверяет владельца с JWT. При восстановлении сохраните `Owner` и свойства нужных действий в `Server:World:ItemKinds`.

Добавьте `FleetOrder` в `Server:Authorization:Players:<игрок>:Commands` и разрешите нужные идентификаторы кораблей в `Items`. Штатный HTTP-хост уже добавляет сообщение в белый список и читает цель из `args.id`. Приказ в `POST /messages` с JWT игрока для `match` имеет форму:

```json
{"gameId":"match","command":"FleetOrder","args":{"id":"s1","action":"Rotation"}}
```

HTTP 202 подтверждает постановку в очередь. При выполнении проверяется дерево прав флотилии. Отказ не меняет игровой объект и передаётся в серверную политику ошибок. Права на собственные корабли восстанавливаются из снимка вместе с правилами.

Для заправки отправьте тот же `FleetOrder`. Основной `id` указывает заправщик в роли `Source`, а `roles.Target` указывает корабль-получатель:

```json
{
  "gameId": "match",
  "command": "FleetOrder",
  "args": {
    "id": "p1-tanker-1",
    "action": "Refuel",
    "roles": { "Target": "p1-s1" }
  }
}
```

Оба объекта должны быть доступны игроку по настройкам хоста и входить в его флотилию. Имена ролей учитывают регистр. Для нового контекстного действия зарегистрируйте `GameContextOrder` как `IGameContextOrder` в DI с именем действия, ролью основного объекта и остальными ролями. Сами шаги задаются обычной конфигурацией действий или в согласованном JSON.

## 13. Проверить завершение боя

Запустите согласованную партию из двух участников и создайте корабли обеих флотилий. Для стрельбы передайте `FleetOrder` с действием `Shooting`. Снаряд продвигается в фазе `World.AdvanceMovement` через действие `ProjectileFlight`. При попадании выполняется `Hit`. Штатный набор шагов уничтожает корабль, когда его здоровье достигло нуля. `Server:ProjectileMaxTicks` ограничивает полёт положительным числом логических тиков, по умолчанию 100 000. Список видов кораблей задаётся `Server:BattleShipKinds` (по умолчанию `Ship` и `Tanker`).

Штатная политика обрабатывает снаряды в порядке снимка подшага. При необходимости зарегистрируйте свою реализацию `IProjectileHitOrder` в DI хоста. Метод `Order` получает кандидатов с двумя объектами и долей подшага, на которой произошёл контакт. Сортировка по `Time` даёт порядок по времени контакта в текущем кадре. Обработчик сохраняет проверку актуальности и выполняет состав `Hit` после выбора кандидата.

Запрос `GET /games/match/result` с JWT для `match` возвращает состояние партии и победителя. После выбывания всей флотилии `p2` ответ имеет вид:

```json
{"hasStarted":true,"isFinished":true,"winner":"p1"}
```

Штатная схема сохраняет свойства движения, здоровья и стрельбы, если они есть у корабля. При переопределении `Server:World:ItemKinds` включите используемые свойства. Суффикс `?` разрешает отсутствие свойства. Возраст летящего снаряда хранится в состоянии боя и восстанавливается независимо от схемы предмета. Незавершённый бой после восстановления продолжает тики и активное движение, завершённый сохраняет победителя.

## 14. Запустить длительную операцию

Структура длительной операции зафиксирована [условием ЛР №2](https://wiki.pmifi.ru/disciplines/ooaad/lab-Implement-the-movement-of-objects) и не подлежит изменению при дальнейшем рефакторинге. Новые механики передают фабрике свой шаг и приёмник команд.

- `Start` создаёт `CommandInjectableCommand`, внедряет через `ICommandInjectable` макрокоманду шага и повторной отправки и отправляет оболочку через `SendCommand`.
- `SendCommand` вызывает `ICommandReceiver.Receive`. После успешного шага в хвост очереди ставится та же оболочка.
- `Stop` за константное время внедряет в оболочку пустую команду. Действующий запуск пропускает повторный `Start`. После `Start → Stop → Start` новый запуск получает собственную оболочку.

В примере `game` — игра, а `move` и `checkCollisions` — готовые игровые команды. Соберите один шаг как макрокоманду и создайте пару команд управления.

```csharp
var step = new MacroCommand([move, checkCollisions]);
var operation = new LongOperationFactory().Create(step, new CommandReceiver(game.Post));
game.Post(operation.Start);
```

Сохраните `operation` и при необходимости поставьте `operation.Stop` в ту же очередь. Вызывайте `Game.Post` на её потоке-владельце. При запуске нескольких операций создайте отдельную пару для каждой. Если шаг должен повторяться с заданным интервалом, используйте планирование по времени. Немедленное добавление в хвост даёт порядок FIFO.

## 15. Подключить тики игры

В игровом пакете объявите макрокоманду через `RegisterMacro`, а её шаги — через `RegisterMacroStep`. Свяжите её с повторяемым тиком через `RunTick`. В аргументах передайте свежий список объектов, если он нужен шагам.

```csharp
var tick = new GamePluginMacro("Plugins.Example.Tick", typeof(IReadOnlyCollection<IGameItem>));
registration.RegisterMacro(tick);
registration.RegisterMacroStep(tick, "Plugins.Example.Advance", (game, args) =>
    new AdvanceCommand((IReadOnlyCollection<IGameItem>)args[0]));
registration.RunTick(tick, game =>
    [game.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()]);
```

Сервер запускает повторяемый тик в очереди партии. Одноразовый шаг доступен как `GameTickDependencies.Step`. Штатный бой добавляет движение и коллизии через выбранные пакеты, описанные в [сборке боя из DLL](19-plugin-composed-battle.md).

## 16. Перенести работающую партию по HTTP

Проверьте наличие `PeerTransferHost.dll` в обоих процессах. Пакет включён по умолчанию. Если ранее отключали его, задайте `Server__Modules__PeerTransfer=true`. Установите `Server__Jwt__Secret` и `ServerTransfer__SharedKey` в обоих процессах. Используйте один общий случайный межсерверный ключ, например 32 случайных байта в шестнадцатеричной записи. Для удалённых серверов указывайте HTTPS-адреса. Обычный HTTP поддерживается для локального запуска через loopback. На обоих серверах задайте одинаковые схемы `Server:World:ItemKinds` для объектов партии и зарегистрируйте используемые команды.

На принимающем сервере в PowerShell запустите локальную партию с отдельным идентификатором. Источник перенесёт сюда партию `demo`.

```powershell
$env:Server__World__Games__0 = 'target-local'
$env:Server__Snapshots__SnapshotOnStop = 'false'
$env:Server__Snapshots__RestoreOnStart = 'false'
dotnet run --project SpaceBattle/SpaceBattle.Http -- --urls http://127.0.0.1:5001
```

На исходном сервере в другом окне PowerShell настройте адрес получателя и запустите `demo`.

```powershell
$env:Server__World__Games__0 = 'demo'
$env:Server__Snapshots__SnapshotOnStop = 'false'
$env:Server__Snapshots__RestoreOnStart = 'false'
${env:ServerTransfer__Peers__server-b} = 'http://127.0.0.1:5001'
dotnet run --project SpaceBattle/SpaceBattle.Http -- --urls http://127.0.0.1:5000
```

Отправьте запрос на исходный сервер с JWT для `demo` и утверждением `permission = transfer`. Ответ `204` подтверждает перенос. Команды `/messages` для `demo`, отправленные на исходный сервер после переноса, пересылаются получателю. Если в партии запущен бой, его результат доступен на получателе по `GET /games/demo/result`.

```powershell
Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:5000/games/demo/transfer' `
    -Headers @{ Authorization = "Bearer $token" } -ContentType 'application/json' `
    -Body '{"destination":"server-b"}'
```

| Параметр `ServerTransfer` | Значение по умолчанию | Назначение |
|---|---|---|
| `SharedKey` | пусто | включает межсерверный доступ по общему ключу |
| `OperatorToken` | не задан | отдельный Bearer-токен длиной от 32 символов для API оператора |
| `Peers` | пусто | имена и адреса серверов-получателей |
| `RequestTimeout` | `00:00:10` | таймаут одного HTTP-запроса |
| `RetryDelay` | `00:00:01` | пауза между попытками получить решение |
| `PreparedLifetime` | `00:01:00` | время ожидания подтверждения у получателя, больше `RequestTimeout` |


### Повтор переноса при потере ответа

Если сервер вернул 502 при переносе и партия осталась в Moving, восстановите связь и повторите тот же запрос в ту же цель. Пока исход не установлен, сохраните оба процесса и конфигурацию узлов. Получатель сообщит о состоявшейся фиксации или подтвердит отмену. После отмены проверьте, что партия снова в Running на источнике. Подробности в [описании блокировок](architecture/11-concurrency.md).

## Проверка автономной поставки

Из корня репозитория выберите два новых каталога. В PowerShell выполните

~~~powershell
dotnet build SpaceBattle/SpaceBattle.slnx -c Release
dotnet publish SpaceBattle/SpaceBattle.Http -c Release --no-build -p:IsTransformWebConfigDisabled=true -o artifacts/full
dotnet publish SpaceBattle/SpaceBattle.Http -c Release -p:PortableGames=true -p:IsTransformWebConfigDisabled=true -o artifacts/portable
python SpaceBattle/SpaceBattle.PluginTests/check_game_profiles.py artifacts/portable artifacts/full SpaceBattle/SpaceBattle.PluginTests/bin/Release/net10.0
~~~

Для отдельной поставки достаточно третьей команды. Она собирает HTTP-хост с JWT-адаптером, лобби, библиотекой правил и проекциями. При запуске задайте Server__Profile=portable и собственный Server__Jwt__Secret. Ключ Server__GamePlugins__Packages__lamp задаёт путь к LampProbe.dll. Пример конфигурации команды Toggle, прав на объект switch и согласования правил показан в check_game_profiles.py. Для своего пакета замените DLL и описание правил. Изменять Program и регистрацию серверных команд не требуется.

Сценарий создаёт отдельные каталоги для счётчика, шахмат, лампы и боя. Он проверяет физический состав переносимой поставки и зависимости из deps.json, реальные сообщения и проекции первых трёх игр, а также согласование боевых правил и запуск партии. Пакеты для проверки берутся из каталога тестов. Для боевой партии дополнительно копируются BattleContracts и Geometry.GameValues. Исполнение боя до результата проверяет PluginComposedBattleHttpTests. Без PortableGames сохраняется штатная публикация. Профиль minimal отключает пакеты HTTP, а portable оставляет интерфейс для загрузки игр.

## Приказы программ для другой игры

1. Реализуйте `IProgramOrderMapper.Map`. Выберите разрешённую команду и сформируйте её аргументы. Пример `CounterOrderMapper` преобразует действие `Count` в команду `Increment` и отклоняет неизвестные действия. Имя команды нельзя без проверки брать из вывода программы.
2. Зарегистрируйте стратегию через `services.AddShared<IProgramOrderMapper, CounterOrderMapper>()` в своём модуле хоста. При наличии разных игр стратегия может выбирать преобразование по `player.GameId`. Для сервера без флота исключите `FleetOrders` из профиля. При включённых `PlayerPrograms` со штатным отправителем нужна регистрация стратегии. Для запуска программ также нужны реализация языка и источник состояния хода.
3. Зарегистрируйте обработчик через `registration.RegisterCommand(MessageDependencies.CommandKey("Increment"), ...)` в игровом пакете. Настройте разрешённые команды, целевое поле и доступ игрока. Проверьте личность и право на изменение объекта в обработчике. Для дополнительных привязок на этапе сборки партии можно зарегистрировать собственный `IGameOrderModule`.
4. Проверьте `CounterHttpTests.Program_Orders_Reach_The_Counter_Without_A_Fleet_Module`. Тест отправляет уже разобранные приказы через `IProgramOrderFlow.Dispatch` и проверяет состояние в снимке. Вызов внешнего интерпретатора в этот сценарий не входит.

## Подстановка фабрики мира

1. Реализуйте `IGameWorldFactory.Create(string id)`. Возвращайте мир с указанным идентификатором и отдельным хранилищем для каждой партии.
2. В `IServerExtension.Configure` вызовите `registration.UseGameWorldFactory(factory)`. Для прежней фабрики остаётся `UseGameWorldFactory`. Оба метода настраивают один слот, применяется последняя регистрация.
3. Для операций с объектами разрешайте `IGameItemStorage` по `GameItemStorageDependencies.Storage` в области партии. Для доступа к идентификатору и хранилищу вместе используйте `GameWorldDependencies.Context`. При восстановлении создаётся новый мир, куда загружаются данные снимка.
4. Для проверки изоляции и совместимости см. `GameWorldContractTests` и `ExtensibleServerHostTests`.

## Игра только на Game.Contracts

Соберите библиотеку .NET 10 со ссылкой на Game.Contracts.csproj. Внешнему модулю достаточно пространства имён SpaceBattle.Contracts. Пример находится в SpaceBattle/PluginFixtures/LampProbe. Реализуйте публичный класс IGameModule с конструктором без параметров. В Configure объявите объект через OwnedItem и создайте описание состояния через State. Фабрика должна возвращать новый объект на каждую партию. Через Command зарегистрируйте обработчик, через Project выдавайте разрешённые данные игроку, через Snapshot задайте запись и восстановление секции с постоянным именем. Возвращайте отдельные JSON-узлы без ссылок на изменяемое состояние.

Загрузите DLL игры через библиотеку правил. Game.Contracts.dll поставляется с хостом. Загрузчик использует общий экземпляр контрактов. Адаптер проверяет участие отправителя, а разрешения конкретной роли и проверка аргументов остаются обязанностью механики. Формат секции lamp сохранён. Прежние IGamePlugin продолжают загружаться, они нужны для расширенного API макросов и адаптеров. При миграции сохраняйте ключи команд и секций снимков. Не регистрируйте один класс по обоим API, приоритет получает IGamePlugin.

BattleContracts больше не предоставляет доступ к внутренним типам. Обновите BattleRulesPlugin и BattlePresentationHost вместе с ним. Для настройки политики доступны RegisterBattleExecution, UseBattleExecution и DecorateBattleExecution.

## Секции сервера и настройки модулей

Внутри Server доступны Threads, Queues, Scheduling, Placement, Authorization, Snapshots и World. Например, Server:Threads:ThreadCount задаёт число потоков, Server:Scheduling:QuantumMilliseconds задаёт технический квант. Плоские ключи больше не читаются. Изменения файла требуют повторной сборки профиля.

Пакет подключает IServerOptionsContributor через TryAddEnumerable и SharedServices.Describe. Configure читает собственную секцию через IServerModuleSettings.Read<T>, проверяет диапазоны и может отклонить запуск. Настройки приложения доступны из ServerOptions.ModuleSettings. Не добавляйте поля плагинов в общий класс. В HTTP-профиле пакет JWT читает Server:Jwt:Issuer, Audience и Secret. Задайте секрет до запуска. Секрет передавайте через переменную окружения Server__Jwt__Secret. Прямой вызов ServerComposition.Create принимает уже подготовленные настройки.

## Модуль с типизированными данными

Пример — PluginFixtures/LampProbe. Реализуйте IDataGameModule, получите IDataGameState<T> через State и передайте Command<TArgs>, Project<TView> и Snapshot<TData>. Объекты данных определяет игра. Обязательные поля и допустимые значения задаются типами и проверками команды. Для проекции возвращайте отдельное представление состояния.

На границе исполнения EncodedGameState<T> связывает IEncodedState<T> с IGameDataCodec. Встроенные JsonGameDataCodec и XmlGameDataCodec работают с документами конкретного формата. Для XML нужны типы, поддерживаемые DataContractSerializer. Смену кодека проверяет GameDataTests. Штатный HTTP-хост использует JsonModuleAdapter и сохраняет старые JSON-сообщения и снимки. Старые IGameModule и IGamePlugin по-прежнему загружаются.

## Запуск DLL без HTTP

IGamePackageReader.Read принимает имя, путь и при необходимости настройки и функцию поиска разделяемых сборок. Результат передаётся в каталог GameRuleLibrary. GamePackageReader принимает доверенные DLL. HTTP-каталог и приложение командной строки используют одинаковые адаптеры.

Проверка из корня репозитория выполняется двумя командами.

    dotnet build SpaceBattle/PluginFixtures/LampProbe -c Release
    dotnet run --project SpaceBattle/PluginFixtures/ModuleProbe -c Release -- SpaceBattle/PluginFixtures/LampProbe/bin/Release/net10.0/LampProbe.dll

Пример поднимает локальную партию с подтверждённым участником, переключает лампу и после восстановления проверяет второе переключение. Профиль предназначен только для локального теста.

## Узкая регистрация игровых пакетов

IGamePluginRegistration остаётся входом старых плагинов. Из Configure передавайте потребителю необходимые контракты IPluginCommandRegistration, IPluginServiceRegistration, IPluginSnapshotRegistration, IPluginMacroRegistration, IPluginLifecycleRegistration, IPluginItemRegistration, IPluginRuleRegistration или IPluginCodeGenerationRegistration. Они записывают декларации в одну регистрацию пакета. Один ключ нельзя занять два раза через разные входы. Примеры — GameStateBuilder и MovementPlugin.RegisterToggle.

## Матч с несколькими участниками

См. PluginFixtures/DuelProbe. Модуль вызывает builder.Require<IMatchRegistration>().Register с именем секции, именем команды и реализацией IMatchRules. Create получает список участников. Apply работает с изолированной копией данных. View строит представление для конкретного участника. Пока матч идёт, Result возвращает null. Готовый результат запрещает новые ходы и доступен через маршрут результата.

Состояние должно полностью сохраняться в выбранном представлении. Текущий адаптер использует System.Text.Json с веб-настройками, публичные свойства и объектные проекции. Внешние побочные эффекты внутри Apply не откатываются автоматически. Окончание матча не удаляет его из хоста. Старая точка IGameModule остаётся доступной.

## Зависимости фабрик плагинов

Регистрация RegisterFrom(output, input, create) объявляет обязательный вход и передаёт его в create. Для нескольких входов используйте цепочку Using на ключе поставщика и разрешайте эти входы в фабрике. Граф использует фактическое время жизни поставщика. Общий сервис не должен напрямую удерживать временный вход. Для отложенного получения передавайте фабрику.

Произвольные вызовы Resolve внутри существующих делегатов заранее обнаружить нельзя. Синхронный повторный вход в тот же сервис одного скоупа отклоняется при разрешении. Диагностика содержит цепочку ключей. Это не детектор взаимных блокировок между потоками.

## Логический шаг игры

В IDataGameModule запросите builder.Require<IMatchSchedules>(). Передайте Schedule правила и политику Turns, Rounds, Events либо собственную IStepPolicy. Используйте полученные правила при регистрации матча. Turns начинает с первого участника. Rounds фиксирует решение каждого участника по одному разу, сохраняя порядок исполнения команд. Одновременный расчёт результатов всей группы при необходимости реализует сама игра. Events ожидает входные события в строго возрастающем порядке по номеру и последовательности, очередь будущих событий не создаётся.

Стратегия не читает часы сервера. Для ускоренного прогона подавайте тот же упорядоченный журнал без задержек. Штатные тики остаются отдельным механизмом. При смене модели для существующей игры потребуется миграция снимка.

## Временное делегирование

В модуле зарегистрируйте IGameAccessRules. Фабрика Create получает идентификатор текущей партии и её участников. При повторной сборке скоупа источник правил создаётся снова. Для DelegatedAccessRule передайте чтение текущего логического шага и функцию, возвращающую серверные разрешения объекта. Интервал AccessWindow включает From и исключает Until. Пустой набор не предоставляет прав, явный Deny важнее Allow. Для нейтрального объекта можно предоставить только чтение группе участников. Проверки отдельных разрешённых идентификаторов и прав каждой роли продолжают действовать.

Хранение списка делегирования и его восстановление из снимка обеспечивает модуль, который владеет разрешениями. Нового маршрута выдачи прав нет.

### Переход на ServerOptionsBuilder

В ServerOptions остаются семь секций ядра и источник настроек модулей. В C# замените `options.ThreadCount` на `options.Threads.ThreadCount`, `options.Players` на `options.Authorization.Players`, `options.Games` на `options.World.Games`. Обновите и пересоберите внешние пакеты, использующие плоские свойства. Пример прямого запуска с JWT приведён выше. Сервер передаёт им только используемые секции.

1. В HTTP-хосте укажите вложенные секции. Например, Server__World__Games__0 задаёт первую игру, Server__Jwt__Secret задаёт секрет JWT.
2. ServerOptionsBuilder копирует исходные секции, применяет шаги Configure по порядку и проверяет число потоков, ёмкость очереди, число реплик и квант. Каждый Build повторяет шаги на новой копии. Не запускайте потоки и не выполняйте необратимые операции в Configure.
3. HTTP-хост собирает профиль с IServerOptionsContributor. При создании экземпляра сервера ServerComposition применяет к его копии шаги AddOptions и снова проверяет результат до регистрации в IoC.
4. Для новой секции плагина используйте собственный тип и `profile.ModuleSettings?.Read<MyOptions>("MyPlugin")`. При прямом запуске добавьте шаг `.Configure(o => o.ModuleSettings = new ModuleSettings<MyOptions>("MyPlugin", settings, o.ModuleSettings))`. Декоратор передаёт остальные имена предыдущему источнику. Источник разделяется между сборками, поэтому передавайте неизменяемые настройки плагина. Коллекции секций ядра копируются независимо.

## Перенос работающей партии между двумя устройствами

Два узла A и B запускают одну сборку с профилем `full`. На обоих должны быть установлены пакеты партии с одинаковыми именами, контрактами, правилами и совместимыми схемами. Профиль выбирается переменной `Server__Profile`. Для партии с автоматическими программами установите исполнитель и нужные модули на B. Процесс Docker и файлы хоста сами по сети не копируются.

1. На B настройте HTTPS с сертификатом, которому доверяет A. Имя в сертификате должно совпадать с сетевым именем B. Разрешите вход на выбранный порт с A. Обычный HTTP поддерживается только на loopback для проверки на одной машине. У B не должно быть своей партии с переносимым ID. В частности, установите `Server__World__Games__0` в другое имя, если переносите demo.
2. Задайте одинаковый случайный межсерверный ключ `ServerTransfer__SharedKey` длиной минимум 32 символа на A и B. Отдельно согласуйте открытые параметры и ключ проверки игровых JWT (`Server__Jwt__Issuer`, `Server__Jwt__Audience`, `Server__Jwt__Secret`). Никогда не подставляйте межсерверный ключ вместо JWT игрока.
3. На A укажите `ServerTransfer__Peers__backup=https://node-b.example:8443`, заменив адрес на реальный адрес B. На A задайте отдельный случайный `ServerTransfer__OperatorToken` длиной от 32 символов. Настройки читаются при запуске. У обоих узлов должны быть собственные каталоги данных.
4. Запросите список у A и выберите активную партию. Пример PowerShell использует переменные окружения текущего оператора и HTTPS.

```powershell
$origin = 'https://node-a.example:8443'
$auth = @{ Authorization = "Bearer $env:ServerTransfer__OperatorToken" }
Invoke-RestMethod "$origin/operations/transfers" -Headers $auth
$body = @{ gameId = 'demo'; destination = 'backup' } | ConvertTo-Json
Invoke-RestMethod "$origin/operations/transfers" -Method Post -Headers $auth -ContentType 'application/json' -Body $body
```

5. С тем же игровым JWT запросите `GET /games/demo/state` на A и B. Клиент продолжает отправлять команды на A через `POST /messages`. Сверяйте идентификаторы и развитие состояния, поскольку два чтения могут попасть в разные тики.

### Что гарантирует перенос

Во время подготовки A буферизует команды. До подтверждения B проверяет снимок. После подтверждения A пересылает последующие сообщения и проксирует GET для state, result, round, replay и orders/{orderId}. Прокси передаёт Bearer игрока и параметры запроса. Узел B сам проверяет JWT. Cookie и операторские заголовки не копируются. Глубина цепочки ограничена восемью переходами. При отказе до подтверждения маршрут отменяется. Если результат подтверждения неизвестен, проверьте состояние обоих узлов до ручного запуска копии.

Адрес сохраняется, пока A доступен. Таблица маршрутов хранится в памяти. Чтение во время переноса ждёт завершения до RequestTimeout, при сетевой ошибке возможен 503. Не повторяйте автоматически уже отправленную команду при неизвестном результате. Загрузка программ, лобби и управление оператором не проксируются. Старые квитанции доступны только при наличии соответствующих данных на B. Для восстановления после отказа самого A нужен внешний устойчивый маршрутизатор.

### Контракты модулей и снимков

В extensions.moduleVersions хранятся формат 1, active и pending. Идентификатором служит имя пакета. В каждом пакете один IVersionedGamePlugin может объявить PluginProfile. Contract и Rules должны совпасть. Requires проверяется по Provides всех выбранных пакетов. Зависимости пакетов берутся из DependsOn. Если профиль не задан, применяются версии 1 и необязательные секции версии 1. При изменении семантики автор пакета должен повысить версию правил. Совпадение версий не проверяет идентичность DLL.

Обязательные данные объявляйте явно через PluginSectionSchema. Шаг ISectionMigration с From = N преобразует копию данных из N в N+1. Два шага с одинаковым началом, разрывы и чтение более новой версии отклоняются. Валидатор проверяет итог до активации. Чужие необязательные секции отбрасываются. Исходная запись хранилища сохраняется до следующей успешной замены поколения. Снимки плагинов без moduleVersions отвергаются. Перед обновлением сохраните комплект старых пакетов и снимок отдельно. Откат к нему потеряет последующие ходы.

Для сборки расширений используйте IGameWorldFactory, GameWorldDependencies, BattleServices, IHttpProgramOrderSubmission и явный IProgramOrderMapper. Передавайте регистраторам конкретные секции профиля. Пересоберите внешние DLL. Обновляйте оба узла до начала сетевого переноса.

## Перезапуск источника после переноса

Укажите в `ServerTransfer:RoutesPath` отдельный путь для каждого процесса на постоянном томе. По умолчанию используется `data/transfer-routes.json` относительно рабочего каталога. Один файл обслуживает один источник. Сохраните соответствие имён в `ServerTransfer:Peers` и адресов после обновления.

1. До отправки снимка источник записывает ID партии и имя получателя с признаком Committed=false. Если запись не удалась, перенос не запускается.
2. При подтверждении источник заменяет файл записью Committed=true. При обычном отказе и возврате в Running запись удаляется.
3. После перезапуска источник исключает эти ID из локального запуска и восстановления. Запросы состояния, результата, раунда, повтора и статуса приказа идут получателю. Для POST /messages партию определяет проверенный токен. Получатель проверяет доступ самостоятельно.
4. При неизвестном результате запросы возвращают 503. Остановите источник, проверьте фактического владельца на обоих узлах и сохраните резервную копию журнала. Подтвердите запись только при работающей копии на получателе. Удалите её только после отмены на получателе и проверки пригодного снимка источника. При неопределённости оставьте блокировку.
5. Для проверки перенесите тестовую партию, перезапустите источник с тем же файлом и запросите состояние по прежнему адресу. Отправьте команду и проверьте результат у получателя. Отсутствие файла означает чистый запуск. Потеря тома, отказ самого адреса источника и автоматический выбор нового владельца требуют отдельной инфраструктуры.
