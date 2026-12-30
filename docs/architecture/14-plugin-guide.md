# 14. Подключение плагинов к ядру

Плагин — отдельная .NET-библиотека, которая объявляет свою точку входа. Хост обнаруживает публичные реализации нужного контракта, проверяет регистрацию и подключает её к своему жизненному циклу. Код библиотеки выполняется в процессе сервера, поэтому устанавливайте доверенные пакеты. Изоляция загружаемых сборок позволяет разделять зависимости, а запуск пользовательских программ игроков выполняется в специализированном исполнителе.

## 14.1. Какую точку входа выбрать

| Что добавляем | Точка входа | Минимальная ссылка проекта | Где подключается |
| --- | --- | --- | --- |
| Самостоятельная игра со своим состоянием и действиями | `IGameModule`, `IDataGameModule` | Game.Contracts | Каталог игровых пакетов, выбор в правилах партии |
| Игра с прямой модульной регистрацией платформы | `IApplicationModule` + `IGamePluginSource` | SpaceBattle.GameIntegration (через него доступны Game.Contracts и Platform.Contracts) | Тот же каталог игр |
| Правило существующего боя, механика, шаг тика или новый предмет | `IGamePlugin`, узкие контракты вроде `ICommandContribution` | SpaceBattle.Lib и требуемые контракты механик | Правила партии, допустимые горячие дополнения |
| HTTP-маршрут, интеграция, инфраструктура сервера | `IHttpHostModule`, при необходимости `IHttpRouteModule`, `IBattleExtension` | SpaceBattle.Http.Contracts и Microsoft.AspNetCore.App | Профиль HTTP-хоста, запуск процесса |
| Самостоятельное прикладное приложение со своим журналом | `IApplicationModule` + `IApplication` и `INamedOperation` | Platform.Contracts | UniversalHost |
| Формат аргументов, снимка, доступ или метрики универсального приложения | `IApplicationModule` с регистрацией выбранного сервиса | Platform.Contracts | Дополнительные DLL в профиле установки UniversalHost |

Выбирайте минимально необходимый уровень API. Простая игра может сохранить независимость от SpaceBattle.Lib. Боевая механика на существующих объектах использует ключи и контракты ядра. HTTP-инфраструктура подключается на уровне хоста.

## 14.2. Быстрый старт с отдельной игрой

В качестве первого пакета используется `CounterProbe` — готовая тестовая игра, которая создаёт один объект владельца, увеличивает счётчик, отдаёт проекцию и сохраняет значение в снимке.

### Создание проекта

В репозитории есть [проект CounterProbe](../../SpaceBattle/PluginFixtures/CounterProbe/CounterProbe.csproj). Новый игровой пакет с таким контрактом является библиотекой net10.0. Пример проекта в отдельном каталоге внутри `SpaceBattle/PluginFixtures`:

~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../../../Server/Game.Contracts/Game.Contracts.csproj" />
  </ItemGroup>
</Project>
~~~

Путь в ProjectReference относителен к каталогу вашего проекта. Публичная точка входа должна иметь конструктор без параметров и реализовать `IGameModule`. Реальное содержимое [Counter.cs](../../SpaceBattle/PluginFixtures/CounterProbe/Counter.cs):

~~~csharp
using System.Text.Json.Nodes;
using SpaceBattle.Contracts;

namespace SpaceBattle.PluginFixtures;

public sealed class Counter : IGameModule
{
    public void Configure(IGameModuleBuilder builder)
    {
        builder.OwnedItem("Counter", "total", players => players.Single());

        var value = builder.State("Counter.Value", () => new State());
        value.Command("Increment", (state, _, _) =>
            state.Count = checked(state.Count + 1));
        value.Project((state, _) => new JsonObject { ["count"] = state.Count });
        value.Snapshot("counter", state => JsonValue.Create(state.Count),
            (state, data) => state.Count = data.GetValue<int>());
    }

    private sealed class State
    {
        public int Count { get; set; }
    }
}
~~~

Здесь `OwnedItem` объявляет предмет `total`, принадлежащий единственному участнику. `State` задаёт создание состояния на экземпляр партии. `Command` регистрирует команду протокола `Increment`. `Project` возвращает документ для чтения через HTTP. `Snapshot` сохраняет и восстанавливает секцию `counter`.

Контракты используются в [GameModuleBuilder](../../SpaceBattle/SpaceBattle.GameIntegration/GameModuleBuilder.cs) и [GameStateBuilder](../../SpaceBattle/SpaceBattle.GameIntegration/GameStateBuilder.cs). Последний проверяет участие игрока в партии перед созданием команды. Для многопользовательского режима проверяйте, какие действия разрешены конкретному участнику, и настраивайте правила доступа к предметам.

### Сборка DLL

Выполните из корня отдельной копии проекта в PowerShell:

~~~powershell
dotnet build SpaceBattle/PluginFixtures/CounterProbe -c Release
~~~

Файл появится в `SpaceBattle/PluginFixtures/CounterProbe/bin/Release/net10.0/CounterProbe.dll`.

### Запуск локального HTTP-хоста

Для ручной проверки создадим изолированный локальный стенд с одной учётной записью. Нужен .NET 10 и PowerShell 7. В первой консоли из корня копии подготовьте настройки и запустите хост:

~~~powershell
$ErrorActionPreference = 'Stop'

function New-LocalPasswordHash([string]$Password) {
    $salt = [System.Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
    $hash = [System.Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2(
        $Password, $salt, 600000,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256, 32)
    [Convert]::ToBase64String([byte[]]($salt + $hash))
}

$env:Server__Profile = 'demo'
$env:Server__Jwt__Secret = [Convert]::ToBase64String(
    [System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:Server__GamePlugins__AdminToken = Read-Host 'Токен оператора' -MaskInput
$env:Server__GamePlugins__Storage = Join-Path ([IO.Path]::GetTempPath()) (
    "spacebattle-counter-" + [Guid]::NewGuid().ToString('N'))
$env:Server__Snapshots__RestoreOnStart = 'false'
$env:Server__Snapshots__SnapshotOnStop = 'false'
$env:Server__World__Games__0 = 'docs-empty'

$env:PlayerTokenIssuance__Accounts__alice__PlayerId = 'alice'
$env:PlayerTokenIssuance__Accounts__alice__PasswordHash = New-LocalPasswordHash (
    Read-Host 'Пароль Alice' -MaskInput)
$env:PlayerTokenIssuance__GamesByPlayer__alice__0 = 'docs-counter'

$env:Server__Authorization__AllowedCommands__2 = 'Increment'
$env:Server__Authorization__CommandTargets__Increment = 'id'
$env:Server__Authorization__Players__alice__Commands__0 = 'Increment'
$env:Server__Authorization__Players__alice__Items__0 = 'total'

python scripts/publish_spacebattle.py artifacts/host5075 full
cd artifacts/host5075
dotnet exec --runtimeconfig SpaceBattle.Http.runtimeconfig.json --additional-deps SpaceBattle.Http.deps.json UniversalHost.dll --serve modules/server.json --urls http://127.0.0.1:5075
~~~

Профиль `demo` подключает валидатор JWT, RuleLibrary, Lobby, Projections, PlayerTokens и FleetOrders. Для теста счётчика важны библиотека пакетов, выдача токена игроку, лобби и проекции. Выдача токена в игру не создаёт права на выполнение команды. Права `Increment` и предмета `total` заданы отдельно.

### Опубликовать DLL и запустить партию

Когда хост слушает порт 5075, во второй консоли PowerShell выполните:

~~~powershell
$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:5075'
$game = 'docs-counter'
$rules = "/games/$game/rules"
$dll = (Resolve-Path SpaceBattle/PluginFixtures/CounterProbe/bin/Release/net10.0/CounterProbe.dll).Path

$operator = Read-Host 'Тот же токен оператора' -MaskInput
$admin = @{ Authorization = "Bearer $operator" }
Invoke-RestMethod -Method Put -Uri "$base/rule-library/plugins/counter-v1" `
    -Headers $admin -InFile $dll -ContentType 'application/octet-stream'

function Send-Json($method, $path, $value, $headers = @{}) {
    Invoke-RestMethod -Method $method -Uri "$base$path" -Headers $headers `
        -ContentType 'application/json' -Body (ConvertTo-Json -InputObject $value -Depth 8 -Compress)
}

$login = Send-Json Post '/auth/player-token' @{
    login = 'alice'
    password = (Read-Host 'Тот же пароль Alice' -MaskInput)
    game = $game
}
$player = @{ Authorization = "Bearer $($login.accessToken)" }

Send-Json Post "$rules/lobby" @('alice') $player
$proposal = Send-Json Put $rules @{
    actions = @{}
    plugins = @('counter-v1')
} $player
$revision = $proposal.revision
Invoke-RestMethod -Method Post -Uri "$base$rules/$revision/confirm" -Headers $player
Invoke-RestMethod -Method Post -Uri "$base$rules/$revision/start" -Headers $player

Send-Json Post '/messages' @{
    gameId = $game
    command = 'Increment'
    args = @{ id = 'total' }
} $player
~~~

При публикации версия пакета попадает в каталог под именем `counter-v1`, а запуск правила выбирает её для конкретной партии. Сообщение со статусом HTTP 202 принято в очередь. Для проверки результата получите проекцию после завершения команды:

~~~powershell
foreach ($attempt in 1..30) {
    $view = Invoke-RestMethod -Method Get -Uri "$base/games/$game/state" -Headers $player
    if ($view.count -eq 1) { break }
    Start-Sleep -Milliseconds 100
}
if ($view.count -ne 1) { throw 'Команда не изменила счётчик вовремя' }
ConvertTo-Json -InputObject $view -Compress
~~~

Ожидаемое состояние — `{"count":1}`.

Для воспроизводимой проверки с двумя субъектами, снимком и восстановлением запустите тест с именем `Versioned_Counter_Snapshot_And_Uninterrupted_Game_Reach_The_Same_Count` либо все [CounterHttpTests](../../SpaceBattle/SpaceBattle.PluginTests/CounterHttpTests.cs):

~~~powershell
dotnet test SpaceBattle/SpaceBattle.PluginTests -c Release --filter 'FullyQualifiedName~CounterHttpTests'
~~~

Для автоматического стенда без HTTP используется [ModuleProbe](../../SpaceBattle/PluginFixtures/ModuleProbe/Program.cs), который создаёт сервер, загружает игру-лампу и проверяет команду и восстановление снимка. Для получения подробных инструкций по токенам и настройке локального боя см. [07-playbook.md](../07-playbook.md).

## 14.3. Игровой пакет через общий IApplicationModule

У самостоятельной игры есть прямой вариант модульной регистрации, введённый в [PR #209](https://github.com/stwz13/SpaceBattle/pull/209). Новый пакет ссылается на SpaceBattle.GameIntegration и объявляет публичный модуль `IApplicationModule`. Рассмотрим готовый [ProfileLampProbe](../../SpaceBattle/PluginFixtures/ProfileLampProbe/ProfileLamp.cs).

~~~csharp
using Platform.Contracts;
using SpaceBattle.Modules;

namespace SpaceBattle.PluginFixtures;

public sealed class LampModule : IApplicationModule
{
    public string Id => "lamp.profile";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IGamePluginSource, GameModuleSource<ProfileLamp>>(
            Lifetime.Process, multiple: true);
}
~~~

Класс `ProfileLamp` из той же DLL реализует `IGameModule`. Он имеет публичный конструктор без параметров, но сам класс объявлен internal, поэтому сканер пакета находит только `LampModule` как публичный экспорт.

`GameModuleSource<ProfileLamp>` создаёт декларацию игры через существующий адаптер. Внутри `ProfileLamp.Configure` регистрируются `OwnedItem`, `State`, команда `Toggle`, проекция `lit` и секция снимка `lamp`. Смотрите [полную реализацию](../../SpaceBattle/PluginFixtures/ProfileLampProbe/ProfileLamp.cs).

~~~powershell
dotnet build SpaceBattle/PluginFixtures/ProfileLampProbe -c Release
~~~

Подключение DLL выполняется тем же маршрутом загрузки и выбора игровых пакетов, что описан для CounterProbe. Для лампы настройте разрешённую команду `Toggle`, привязку к полю `id` и право на предмет `switch`. Сообщение имеет вид:

~~~json
{"gameId":"docs-lamp","command":"Toggle","args":{"id":"switch"}}
~~~

После первого разрешённого сообщения проекция содержит `{"lit":true}`. Конкретный класс лампы выбирает состояние через игровой скоуп. Тест [GameModuleContractTests_Lamp_Resumes_Without_Sharing_State_Or_Accepting_Strangers](../../SpaceBattle/SpaceBattle.PluginTests/CounterHttpTests.cs) проходит одинаковый сценарий для двух DLL — `LampProbe.dll` (прежний контракт) и `ProfileLampProbe.dll` (прямой модуль профиля).

~~~powershell
dotnet test SpaceBattle/SpaceBattle.PluginTests -c Release --filter 'FullyQualifiedName~GameModuleContractTests_Lamp'
~~~

Если пакет публикует несколько игровых источников, зарегистрируйте каждый как `IGamePluginSource` с `multiple: true`. У модулей должны быть разные ID. Источник создаёт декларации для подготовки пакета. Состояние будущей партии размещается в игровых фабриках, а профиль подготовки закрывается сразу после получения деклараций.

## 14.4. Механика существующего боя

Для дополнения движка используйте SpaceBattle.Lib и минимальный необходимый интерфейс регистрации. Например, [RepairPlugin](../../SpaceBattle/Examples/RepairPlugin/RepairPlugin.cs) реализует `ICommandContribution`, который наследует `IGamePlugin`. Он публикует команду `Repair` через `IPluginCommandRegistration`.

~~~csharp
public sealed class RepairPlugin : ICommandContribution
{
    public void RegisterCommands(IPluginCommandRegistration registration) =>
        registration.RegisterCommand(MessageDependencies.CommandKey("Repair"), Create);

    // Create — фабрика команды; она проверяет сообщение
    // и разрешает нужные зависимости текущей партии.
}
~~~

Этот фрагмент показывает место регистрации, полный исходник с фабрикой находится по ссылке выше. Команда получает цель и количество очков здоровья, проверенные фабрикой. `ICommand` определён в Platform.Runtime; игровой пакет должен импортировать это пространство имён. Если в коде одновременно используется App.ICommand, явно квалифицируйте один из интерфейсов. Для ранее собранных пакетов требуется пересборка под текущую версию Runtime, в которой изменено пространство имён.

В сложной механике `IGamePluginRegistration` объединяет следующие точки расширения.

| Метод | Назначение | Важная граница |
| --- | --- | --- |
| `RegisterCommand(key, factory)` | Зарегистрировать команду | Фабрика получает аргументы объявленного ключа и `IGamePluginServices` |
| `RegisterService(GamePluginService<T>, factory)` | Свой сервис механики | `Declare` — один экземпляр на партию, `DeclareTransient` — создание при разрешении |
| `RegisterDependency<T>` / `RequireDependency<T>` | Публикация типизированного ключа или требование поставщика | Свой ключ именуйте под `Plugins.` |
| `RegisterItemKind`, `RegisterItemProperties`, `RegisterInitialization` | Свой тип и инициализация предметов | Начальное состояние создаётся в пределах партии |
| `RegisterGeneratedCommands`, `RegisterGeneratedAdapters` | Команды и адаптеры для генерации Roslyn | Интерфейсы описывают доступные возможности объекта |
| `RegisterAction` и `RegisterRuleParameter` | Разрешённые действия и параметры правил | Публикация и проверка состава на старте |
| `RegisterMacro`, `RegisterMacroStep`, `RequireCommand` | Макрокоманды и внешние фазы | Совместимые аргументы и порядок фаз |
| `RunTick` | Выбор собственного повторяющегося тика | Для партии выбирается один совместимый поставщик |
| `RegisterSnapshotSection` | Сохранение / восстановление состояния механики | Уникальное имя секции, стабильная схема данных |
| `RegisterLifecycle`, `ActivateAfterTick` | Объект жизненного цикла, отложенная активация пакета | Пауза и перенос, публикация на границе успешного тика |

Все сигнатуры и поддерживаемые ограничения доступны в [IGamePluginRegistration.cs](../../SpaceBattle/SpaceBattle.Lib/Interfaces/IGamePluginRegistration.cs), [GamePluginService.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/GamePluginService.cs) и [GamePluginPackage.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/GamePluginPackage.cs).

### Подключение к партии и работа с зависимостями

Пример создания DLL:

~~~powershell
dotnet build SpaceBattle/Examples/RepairPlugin -c Release
~~~

Путь выходной сборки — `SpaceBattle/Examples/RepairPlugin/bin/Release/net10.0/RepairPlugin.dll`. Установите файл и зависимости в отдельный каталог хоста. В конфигурации `Server` зарегистрируйте имя версии пакета (относительный путь отсчитывается от каталога приложения):

~~~json
{
  "GamePlugins": {
    "Packages": {
      "repair-v1": "plugins/repair-v1/RepairPlugin.dll"
    }
  }
}
~~~

Такой фрагмент помещается внутрь секции `Server` файла настроек. Абсолютный путь также поддерживается. Для DLL без дополнительных файлов можно опубликовать сборку через `PUT /rule-library/plugins/repair-v1`. Маршрут требует операторский токен из `Server:GamePlugins:AdminToken`, поддерживает имя новой версии и ограничивает размер загрузки 8 МиБ.

Добавьте получателю команды право `Repair`, имя целевого поля `shipId` в `Server:Authorization:CommandTargets` и право на нужный предмет. Предмет уже должен иметь свойство `Health`. Команду можно отправить в работающую партию после выбора или активации пакета:

~~~json
{
  "gameId": "battle",
  "command": "Repair",
  "args": { "shipId": "s1", "amount": 5 }
}
~~~

Подготовка проверяет уникальность ключей, требования к другим пакетам и контрактам. В низкоуровневых пакетах зависимость на другую DLL по имени может быть объявлена атрибутом `DependsOn`. `IGamePluginServices.Resolve<T>` используется в фабриках для получения данных текущей партии; исполнители команд принимают интерфейсы через конструктор.

[Пример штатного движения](../../SpaceBattle/Plugins/MovementPlugin/MovementPlugin.cs) использует команды, сервис движения, параметр скорости, адаптер, регистрацию действия и секцию снимка. Для собираемого из нескольких DLL боя см. [сборку партии из DLL](../19-plugin-composed-battle.md) и [справочник IoC-ключей](../04-ioc-keys.md). Для открытых макрокоманд и добавления стадии — [главу 10](10-extension-guide.md).

### Горячая активация и обновление

`PUT /games/{id}/plugins/{package}` позволяет оператору добавить совместимое расширение на границе игровых команд. Пакеты с инициализацией нового состояния на старте, новым тиком и другими требованиями старта выбираются через согласованные правила партии. Публикация действий для игроков также выполняется через правила. Добавление пакета не заменяет уже активную версию с тем же именем.

Результат `204` этого маршрута подтверждает принятие регистрации. Если пакет объявил `ActivateAfterTick()`, публикация ждёт успешного тика прежней конфигурации; это ожидание сохраняется в снимке. При конфликте регистраций сервер отвергает кандидат. Контракт не предусматривает произвольное снятие работающих механик по одному DLL-файлу.

[GamePluginEndpoints.cs](../../SpaceBattle/Plugins/RuleLibraryHost/GamePluginEndpoints.cs) · [GamePluginScope.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/GamePluginScope.cs). Полное описание — [09-command-plugins.md](../09-command-plugins.md).

## 14.5. HTTP-пакет или серверное расширение

HTTP-пакеты загружаются при старте ASP.NET Core, через `IHttpHostModule.Configure(IServiceCollection, IConfiguration)`. Добавляемые маршруты объявляет `IHttpRouteModule.Map(WebApplication)`.

Реальный [GameProjectionHostModule](../../SpaceBattle/Plugins/GameProjectionHost/GameProjectionHostModule.cs):

~~~csharp
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpaceBattle.Http;

public sealed class GameProjectionHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration) =>
        services.TryAddEnumerable(
            SharedServices.Describe<IHttpRouteModule, GameProjectionEndpoints>());
}
~~~

Класс [GameProjectionEndpoints](../../SpaceBattle/Plugins/GameProjectionHost/GameProjectionEndpoints.cs) регистрирует GET-маршруты состояния и результата. Для защищённых запросов используется общая аутентификация игрока и проверка `GameId`. Доступ к состоянию живой партии выполняется через очередь партии.

Проект такого пакета ссылается на `SpaceBattle.Http.Contracts` и `Microsoft.AspNetCore.App`; [пример csproj](../../SpaceBattle/Plugins/GameProjectionHost/GameProjectionHost.csproj). Пакет не ссылается на исполняемую сборку SpaceBattle.Http.

Установленный пакет задайте конфигурацией `Server:HostPlugins:<имя>` с путём DLL. Для именованного профиля `Server:Profile` добавьте пакет в его `Modules`; внешний путь задаётся свойством `Path`, зависимости по возможностям обозначаются `Provides/Requires`.

~~~json
{
  "Server": {
    "Profile": "custom",
    "HostPlugins": { "MyHost": "plugins/MyHost/MyHost.dll" },
    "Profiles": {
      "custom": {
        "Modules": {
          "JwtValidation": {},
          "RuleLibrary": {},
          "Lobby": {},
          "Projections": {},
          "MyHost": { "Requires": ["Projections"] }
        }
      }
    }
  }
}
~~~

Это схема настройки для собственного пакета `MyHost.dll`. Проверьте зависимости на поставщиков возможности и корректность путей. Модули обнаруживаются и конфигурируются до регистрации базового сервера. Если новый пакет должен влиять на само ядро, зарегистрируйте нужную реализацию `IBattleExtension` через DI хоста. Контракт `IBattleExtension` используется при сборке в BattleComposition.

Для воспроизводимой поставки штатных HTTP-пакетов используются [HostPackage.props](../../SpaceBattle/Plugins/GameProjectionHost/HostPackage.props), а для переносимого состава — PortablePackage.props. Подробнее о профилях, публикации и порядке жизненного цикла — [20-host-packages.md](../20-host-packages.md) и [11-extension-points.md](../11-extension-points.md).

## 14.6. Прикладные DLL для UniversalHost

Самостоятельное приложение имеет собственный тип сериализуемого состояния и операции. Создайте библиотеку net10.0 с единственной ссылкой на Platform.Contracts. Реальный [TicketsModule](../../Server/PluginFixtures/TicketsFixture/Tickets.cs) регистрирует приложение и четыре независимые операции.

~~~csharp
public sealed class TicketsModule : IApplicationModule
{
    public string Id => "tickets";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IApplication, Tickets>(Lifetime.Process);
        registration.Provide<INamedOperation, CreateOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, AssignOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, CloseOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, ListOperation>(Lifetime.Process, multiple: true);
    }
}
~~~

`NamedOperation<TState, TInput>` позволяет объявлять имя, политику `Allows` и метод `Apply` на типизированном состоянии. Признак `Query` включает режим чтения. Тип `Tickets` формирует набор операций, создаёт Board и проверяет инварианты карточек. Поставщик новой команды с уникальным именем может быть зарегистрирован дополнительным модулем.

[CreateOperation.cs](../../Server/PluginFixtures/TicketsFixture/CreateOperation.cs) · [ListOperation.cs](../../Server/PluginFixtures/TicketsFixture/ListOperation.cs) · [NamedOperationTests.cs](../../Server/Platform.Tests/NamedOperationTests.cs).

### Собрать хост и установить прикладные модули

В отдельной копии выполните команды из корня репозитория:

~~~powershell
$ErrorActionPreference = 'Stop'
$work = Join-Path (Get-Location) ("artifacts/tickets-" + [Guid]::NewGuid().ToString('N'))
$hostDir = Join-Path $work 'host'
dotnet publish Server/UniversalHost -c Release -o $hostDir
if ($LASTEXITCODE -ne 0) { throw 'UniversalHost publish failed' }
dotnet build Server/PluginFixtures/TicketsFixture -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tickets build failed' }
dotnet build Server/Adapters.Extensions -c Release
if ($LASTEXITCODE -ne 0) { throw 'Extensions build failed' }

$modules = Join-Path $hostDir 'modules'
New-Item -ItemType Directory -Path $modules | Out-Null
Copy-Item Server/PluginFixtures/TicketsFixture/bin/Release/net10.0/TicketsFixture.dll $modules
Copy-Item Server/Adapters.Extensions/bin/Release/net10.0/Adapters.Extensions.dll $modules

function Get-PackagePin([string]$path) {
    $resolved = (Resolve-Path -LiteralPath $path).Path
    $name = [Reflection.AssemblyName]::GetAssemblyName($resolved)
    @{
        Id = $name.Name
        Version = $name.Version.ToString()
        Sha256 = (Get-FileHash -LiteralPath $resolved -Algorithm SHA256).Hash
    }
}

$profilePath = Join-Path $modules 'tickets.json'
$profile = @{
    Application = Get-PackagePin (Join-Path $modules 'TicketsFixture.dll')
    Packages = @(Get-PackagePin (Join-Path $modules 'Adapters.Extensions.dll'))
    Tenant = 'demo'
    Instance = 'tickets-demo'
    Owner = @{ Node = 'local'; Generation = 1 }
}
$profile | ConvertTo-Json -Depth 6 |
    Set-Content -LiteralPath $profilePath -Encoding utf8NoBOM
~~~

`Packages` принимает произвольный список дополнительных закреплённых сборок. В примере один пакет предоставляет авторизацию, измерения и кодек XML. Каждую возможность также можно зарегистрировать из независимой DLL. В поле `ApplicationModule` можно указать ID модуля, когда основной пакет экспортирует несколько IApplicationModule. Прежнее поле `Extensions` поддерживается для старых конфигураций.

### Выполнение и просмотр результата

~~~powershell
$hostDll = Join-Path $hostDir 'UniversalHost.dll'
$data = Join-Path $work 'data'
$id = [Guid]::NewGuid()
$request = @{
    Id = $id.ToString()
    Name = 'Create'
    Arguments = '{"Id":"A"}'
} | ConvertTo-Json -Compress

$request | dotnet $hostDll $profilePath $data alice
$request | dotnet $hostDll $profilePath $data alice

@{ Id = [Guid]::NewGuid().ToString(); Name = 'List'; Arguments = '{}' } |
    ConvertTo-Json -Compress | dotnet $hostDll $profilePath $data alice
~~~

Первая операция создаёт заявку A и возвращает версию 1. Повтор с исходным ID возвращает прежний результат и прежнюю версию. `List` возвращает JSON-строку с доступными заявками в поле `Value`. В этом локальном хосте субъект `alice` передаётся в аргументе командной строки как доверенное имя оператора установки; внешнему пользователю HTTP-адаптер должен предоставлять аутентифицированную личность.

Сохранение снимка и восстановление в пустом каталоге:

~~~powershell
$snapshot = Join-Path $work 'tickets.snapshot'
$restored = Join-Path $work 'restored'
dotnet $hostDll $profilePath $data operator save $snapshot
dotnet $hostDll $profilePath $restored operator restore $snapshot
$request | dotnet $hostDll $profilePath $restored alice
~~~

Квитанция ранее выполненной операции сохраняется при восстановлении. Для подключения дополнительной стратегии используйте `IAccess`, `ICheckpointCodec`, `IMeasurements` или `IArgumentDecoder`. Проверки совместимости и повторного исполнения есть в [CapabilityTests.cs](../../Server/Platform.Tests/CapabilityTests.cs), [ArgumentDecoderTests.cs](../../Server/Platform.Tests/ArgumentDecoderTests.cs) и [InstallationTests.cs](../../Server/Platform.Tests/InstallationTests.cs).

Автономную сборку с проверкой восстановления, запретов доступа и переноса можно запустить штатным сценарным тестом:

~~~powershell
python Server/Platform.Tests/check_install.py artifacts/installation.json
python Server/Platform.Tests/check_crash.py artifacts/installation.json
~~~

Перед повтором создайте новую установку через первый скрипт. Команды для переноса владельца и преобразования снимков приведены в [руководстве по переносу](../prepared-transfer.md) и [руководстве по снимкам](../section-checkpoints.md). Проект отдельного HTTP-реестра находится в [`Server/RegistryHost/`](../../Server/RegistryHost).

## 14.7. Проверка перед публикацией нового пакета

| Проверка | Что должно наблюдаться | Способ проверки |
| --- | --- | --- |
| Граница сборок | Пакет загружается со штатным хостом через объявленный контракт | [RuntimeBoundaryTests](../../SpaceBattle/SpaceBattle.PluginTests/RuntimeBoundaryTests.cs), [check_boundaries.py](../../SpaceBattle/SpaceBattle.PluginTests/check_boundaries.py) |
| Совместимость | Прежняя конфигурация и партия с новым пакетом запускаются независимо | Два профиля, два экземпляра в одном процессе |
| Безопасность | Чужой игрок, неразрешённая команда или предмет не изменяют состояние | HTTP-тест с несколькими субъектами и чтением проекции |
| Порядок команд | Шаги и их типы соответствуют макрокоманде; результат измеряется после выполнения очереди | Интеграционный тест через реальную точку входа |
| Дубль и отказ при загрузке | Неверная DLL, повторный ID и конфликтующие ключи отклоняются | [PackageReaderTests](../../SpaceBattle/SpaceBattle.PluginTests/PackageReaderTests.cs), [AdapterTests](../../SpaceBattle/SpaceBattle.PluginTests/AdapterTests.cs), [LoaderTests](../../Server/Platform.Tests/LoaderTests.cs) |
| Снимок | Сохранённый экземпляр восстанавливает состояние, секции и версии модулей | Снимок/остановка, новый экземпляр, продолжение команд |
| Внешняя поставка | Хост запускается из изолированного каталога с установленным набором DLL | [check_game_profiles.py](../../SpaceBattle/SpaceBattle.PluginTests/check_game_profiles.py), standalone install |
| Обновление | Новая версия доступна по новому идентификатору, прежний снимок может найти исходную версию | Версионные пакеты и отдельный тест миграции |

Восстановление игры предполагает доступность версий пакетов, указанных в снимке (`extensions.gamePlugins`, `extensions.moduleVersions`, при отложенной публикации также `extensions.pendingGamePlugins`). Прикладной журнал зависит от закреплённого отпечатка установки. Старые версии пакетов необходимо хранить до завершения использования соответствующих снимков и журналов.

### Проверка примеров этой главы

На дереве исходного кода [f9b0531](https://github.com/stwz13/SpaceBattle/commit/f9b0531421ef41c05606900ddfabff17ca57ef83) в отдельной копии выполнены следующие проверки.

- 65 тестов Platform.Tests, включая состав профиля, регистрацию фабрик и операций, восстановление и обработку аргументов.
- 14 тестов SpaceBattle.PluginTests по фильтру `CounterHttpTests|RuntimeBoundaryTests|PackageReaderTests|AdapterTests`, включая обе разновидности пакета лампы.
- Ручной сценарий HTTP-подключения CounterProbe с профилем demo довёл счётчик до 1.
- Сценарий самостоятельной публикации UniversalHost и Tickets с Adapters.Extensions сохранил версию 1 при повторе команды и при восстановлении снимка.

Проверки выполнены для актуального кода главы. При обновлении примера повторяйте соответствующий сценарий и связанные тесты.

### Диагностика частых проблем

| Симптом | Где искать причину |
| --- | --- |
| DLL существует, но каталог её не видит | Включён ли RuleLibrary, корректен ли `Server:GamePlugins:Packages`, либо успешно ли опубликована версия |
| Пакет найден, но возвращается 400 | Публичная точка входа, конструктор без аргументов, SDK, совместимость общих сборок, JSON настроек, зависимости DLL |
| Версия не публикуется или горячая активация даёт 409 | Уже существующий ID, конфликт ключей, требование выбора пакета на старте, несовместимые действия или макросы |
| 401 / 403 при игре | Токен, `PlayerId`, `GameId`, право на партию, белый список, предмет и его владелец |
| 202, а состояние не изменилось | Проверьте результат обработки очереди, права участника, квитанцию при включённом OrderFeedback, журнал ошибок и правильность аргументов |
| В UniversalHost модуль не найден | SHA-256, имя и версия DLL, класс `IApplicationModule` и поле `ApplicationModule` в профиле |
| Профиль не строится | Повторный ID модуля, дубли поставщиков, версия контракта или зависимость от более короткого времени жизни |
| Восстановление отклонено | Недоступная версия пакета, несовместимая схема, иной отпечаток журнала, несовпадение владельца или нарушение инварианта |

Ссылки на основные главы: [профиль платформы](12-platform.md) · [паттерны и SOLID](13-patterns.md) · [сценарии проверки и разработка](08-playbook.md).
