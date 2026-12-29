# 1. Границы системы и запуск

## Из чего состоит проект

Серверное ядро находится в [`Server/`](../../Server). В нём можно собрать очереди, планировщик, загрузчик пакетов, универсальные хосты, SDK и тесты платформы командой `dotnet test Server/Server.slnx -c Release` из корня репозитория.

Игра находится в [`SpaceBattle/`](../../SpaceBattle). Игровое приложение использует серверные контракты, рабочие потоки и загрузку модулей. Оно собирает партию, подключает правила конкретного боя и предоставляет игровой HTTP API. Аудит границ проверяет, что ссылки проектов из `Server/` остаются внутри этого дерева.

| Часть | Назначение | Примеры |
| --- | --- | --- |
| `Platform.Contracts` | Нейтральный SDK, контракты модулей и прикладных операций | `IApplicationModule`, `IHandler`, `IApplication` |
| `Platform.Runtime` | Профили, области жизни, очереди, серверные потоки, общий командный контракт и маршрутизация | `ProfileBuilder`, `ProfileScope`, `SerialInstance`, `ICommand`, `Server` |
| `Platform.Loader` | Поиск точек входа, загрузка и проверка идентичности сборок | `ApplicationModuleDiscovery`, `ApplicationPackage` |
| `Adapters.Execution`, `Adapters.Http`, `Adapters.Extensions` | Универсальное исполнение прикладных операций с журналом, хранение, транспорт и независимые стратегии | `Instance`, `JournalRecovery`, `HttpBridge`, `ICheckpointCodec` |
| `UniversalHost`, `RegistryHost` | Консольный хост закреплённых DLL и отдельный реестр удалённого хранения | `InstallationPackages`, `ManagementProfile` |
| `LedgerFixture`, `TicketsFixture` | Тестовые модули для проверки платформы | Ledger, Tickets, самостоятельные `INamedOperation` |
| `Game.Contracts`, `Game.ModuleRuntime`, `SpaceBattle.GameIntegration` | SDK самостоятельных игр и адаптеры подключения игровых DLL через общий модульный профиль | `IGameModule`, `IDataGameModule`, `GamePackageReader`, `IGamePluginSource` |
| `SpaceBattle.Lib` | Исполнение партий, объектные контракты, игровая композиция, права, сохранение | `Runtime`, `Games`, `Authorization`, `Registration`, `Serialization` |
| `SpaceBattle.Http` и `SpaceBattle.Http.Contracts` | Сборка приложения, базовые HTTP-маршруты и границы расширений; JWT, программы и связь серверов подключаются модулями | `HostComposition`, `IHttpHostModule`, `IHttpRouteModule` |
| `SpaceBattle.Tests` | Контрактные и модульные тесты, интеграция через HTTP, восстановление, многопоточность и расширения | Тесты очередей, флотов, снимков, переноса, автоматических боёв |
| `SpaceBattle/Assemblies` | Подключаемые сборки IoC и областей видимости | `core.dll` и `scopes.dll` |
| `SpaceBattle/Plugins` и `SpaceBattle/Examples` | Механики и внешние HTTP-модули с отдельной сборкой | Штатный состав боя, метеориты, ремонт, несколько движений за тик |
| `SpaceBattle.PluginTests` и `SpaceBattle/PluginFixtures` | Проверка загрузки и композиции отдельных игровых DLL | Бой со сменным движением, шахматная проекция, ProfileLampProbe |
| `Server/Platform.Tests` и `Server/PluginFixtures` | Проверки платформы, прикладных операций, журналов, жизненного цикла, переноса | Ledger, Tickets, регистрация стратегий и модулей |
| Внешний веб-клиент | Использует серверное API для игры, наблюдения и запросов оператора | Вход, лобби, состояние, итог и перенос |

[Общее решение](../../SpaceBattle.slnx) · [Решение серверного ядра](../../Server/Server.slnx) · [Проект библиотеки](../../SpaceBattle/SpaceBattle.Lib/SpaceBattle.Lib.csproj) · [Проект HTTP](../../SpaceBattle/SpaceBattle.Http/SpaceBattle.Http.csproj) · [Решение пакетов](../../SpaceBattle/Plugins/PluginLibraries.slnx) · [Подробная карта универсальной платформы](12-platform.md)

```mermaid
flowchart LR
    Player["Браузер игрока"] --> Proxy["Node.js шлюз"]
    Operator["Панель оператора"] --> Proxy
    Proxy --> Host["ASP.NET Core"]
    UniversalHost --> Pool["WorkerHost"]
    UniversalHost --> App["SpaceBattleApplication"]
    App --> Session["GameSession"]
    App --> Host
    Host --> Session
    Session --> Game["Игровая партия"]
    Game -->|WorkerAccess| Pool
    Game --> Bot["Среда исполнения программы"]
    Bot --> Game
    Game --> Store["Снимки и архив"]
    Host --> Peer["Другой сервер SpaceBattle"]
    Host --> Modules["Внешние HTTP-модули"]
    Game --> Plugins["Пакеты механик партии"]
```

Состоянием партии владеет сервер. `SpaceBattle.Lib` можно проверять тестами напрямую, а HTTP-хост можно запускать без браузера. Интерфейс игры работает поверх опубликованного API. Внешние модули хоста могут добавить маршруты и сервисы. Пакеты партии предоставляют правила, данные наблюдения и команды. Сквозной тест проверяет, что сборки движка и HTTP-хоста не содержат ссылок на отдельные механики. [Точка входа](../../SpaceBattle/SpaceBattle.Http/HttpApplication.cs) · [Тест границ](../../SpaceBattle/SpaceBattle.PluginTests/PluginComposedBattleHttpTests.cs)

## Что происходит при старте

1. `UniversalHost` читает профиль, создаёт `WorkerHost` и передаёт `WorkerAccess` приложению. При выборе HTTP `HttpBattleProfile` создаёт `WebApplicationBuilder`. `HttpHostModules.Configure` загружает DLL из `Server:HostPlugins` и вызывает `Configure` у экспортируемых `IHttpHostModule`. Примеры — автоматические бои и архив результатов. После этого `HostComposition.Configure` устанавливает базовые зависимости HTTP-хоста.
2. Сборка хоста регистрирует базовые сервисы, фабрики и адаптеры. Модули самого HTTP-приложения могут передать регистрации через `IHostingStartup`. Пример — квитанции. Маршруты переноса подключает пакет `PeerTransferHost` через `IHttpHostModule`. Пакеты механик доступны через каталог и подключаются по правилам конкретной партии.
3. `HttpApplication.Map` подключает штатные маршруты. Затем он собирает `IHttpRouteModule` и вызывает `Map` каждого модуля. Новый модуль может объявить свой маршрут отдельным классом и зарегистрировать его в собственной точке запуска.
4. `SpaceBattleApplication` запускает одну сессию через `IBattleApplication.Start`. Она создаёт или восстанавливает партии на общем пуле. Затем открываются слушатели. В профиле без транспорта можно выполнять операции обслуживания партий. `ServerLifetime` остаётся для автономного HTTP-стенда.
5. При штатном завершении хост останавливает сервер. Настройка `SnapshotOnStop` включает запись полного снимка. `RestoreOnStart` задаёт чтение при следующем запуске. Для интерфейса наблюдения и итогов порядок завершения партии описан отдельно.

[HttpApplication](../../SpaceBattle/SpaceBattle.Http/HttpApplication.cs) · [HostComposition](../../SpaceBattle/SpaceBattle.Http/HostComposition.cs) · [HttpHostModules](../../SpaceBattle/SpaceBattle.Http/Extensions/HttpHostModules.cs) · [BattleSetupReader](../../SpaceBattle/SpaceBattle.Http/BattleSetupReader.cs) · [ServerLifetime](../../SpaceBattle/PluginFixtures/HttpFixture/ServerLifetime.cs) · [Конфигурация](../../SpaceBattle/SpaceBattle.Http/appsettings.json)

## Три механизма композиции и границы их областей

| Уровень | Что в нём живёт | Кто выбирает реализации |
| --- | --- | --- |
| Контейнер ASP.NET Core | HTTP-адаптеры, параметры запуска, шлюзы, журналы, хранилища программ, глобальные каталоги | `HostComposition` и регистрации модулей |
| `App.Ioc` и области видимости | Стратегии игровых ключей, фабрики действий и адаптеров, хранилища и параметры конкретной партии | Серверные `RegisterIoCDependency…`, создание области игры, установка модулей и правил |
| `Platform.Runtime.ProfileScope` | Типизированные поставщики Process/Instance/Call в универсальном приложении и отдельный профиль подготовки игровых пакетов | `IApplicationModule`, `ProfileBuilder`, `GamePackageReader`, `UniversalHost` |

Штатный контейнер .NET подбирает зависимости по типам. Проект называет общие регистрации `TryAddShared` и `AddShared`. Они используют singleton-время жизни контейнера. `TryAddShared` сохраняет приоритет сделанной ранее регистрации, а `TryAddEnumerable` позволяет подключать несколько реализаций одного контракта, например модули маршрутов. Игровому IoC нужны ключи и области, потому что одинаковое действие может собираться по-разному в разных партиях. Зависимость, имеющая время жизни хоста, может быть фабрикой отдельных игровых экземпляров. [HostComposition](../../SpaceBattle/SpaceBattle.Http/HostComposition.cs) · [BattleComposition](../../SpaceBattle/SpaceBattle.Lib/Registration/BattleComposition.cs) · [GameScope](../../SpaceBattle/SpaceBattle.Lib/Scopes/GameScope.cs)

Универсальный профиль не пересобирает игровую область App.Ioc. Для игры он обнаруживает и активирует источники деклараций `IGamePluginSource`, затем `GamePluginPackage.Prepare` переводит их в состав пакета. Для Ledger и Tickets профиль разрешает `IApplication` и набор операций, которые исполняет `Instance`. Подробный граф и времена жизни приведены в [главе 12](12-platform.md).

В регистрации вроде `IoC.Register` интерфейс `App.ICommand` описывает команду инфраструктуры контейнера. `Platform.Runtime.ICommand` описывает работу игровой библиотеки, которую очередь может выполнить. Регистрационный код связывает эти два уровня. Команды предметной области получают адаптеры и сервисы через конструктор, а пакеты объявляют разрешаемые ключи через `IGamePluginRegistration`. [Регистрация сериализации](../../SpaceBattle/SpaceBattle.Lib/Registration/RegisterIoCDependencyGameSnapshot.cs) · [Контракт пакета](../../SpaceBattle/SpaceBattle.Lib/Interfaces/IGamePluginRegistration.cs)

Принцип инверсии зависимостей виден по месту потребления. Код браузера знает маршрут и документ, серверная логика переноса знает `IRemoteServer`, а HTTP-реализация этой границы занимается сетью. `SnapshotGameCommand` принимает `ICommandSnapshotWriter`. Конкретный класс выбирается при сборке приложения. Для оценки принципа подстановки проверяйте обещания контракта, включая ошибки, порядок работы и восстановление. [IRemoteServer](../../SpaceBattle/SpaceBattle.Lib/Runtime/GameTransfer.cs) · [SnapshotGameCommand](../../SpaceBattle/SpaceBattle.Lib/Serialization/SnapshotGameCommand.cs)
