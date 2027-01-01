# 04. Каталог IoC-ключей

GameProjections.State, GameProjections.Result и GameProjections.ProgramTurn разрешают делегат Func<PlayerIdentity, JsonObject?> в скоупе партии. [Контракт проекций](16-state-sections.md).

`GameTicks.Stop` разрешает команду остановки повторяемого тика и приостановки механик конкретной партии. `GamePlugins.GameId` и `GamePlugins.Participants` дают идентификатор и участников партии. [Сборка партии из DLL](19-plugin-composed-battle.md).

Формат: `ключ` (аргументы) → результат. «Кто регистрирует» — класс `RegisterIoCDependency*`, вызывается `.Execute()` в **текущем скоупе**. В новом коде используйте константы из `Dependencies/*Dependencies.cs`, а не строки.
`Platform.Runtime.ICommand` — доменный интерфейс, `App.ICommand` — из `core.dll` ([02-architecture.md](02-architecture.md) §1).

Префиксы (`DependencyNamespaces`): `Adapters`, `Commands`, `Properties`, `Contexts`, `Factories`, `Storages`, `Games`, `Items`, `Messages`, `Routing`, `Serialization`, `Server`, `ServerThreads`.

## A. Контейнер (`scopes.dll`, после `new InitCommand().Execute()`)

| Ключ | Аргументы | Результат |
|---|---|---|
| `IoC.Register` | `string key, Func<object[],object>` | `App.ICommand` |
| `IoC.Scope.Create` / `IoC.Scope.Create.Empty` | – | скоуп |
| `IoC.Scope.Current` | – | текущий скоуп |
| `IoC.Scope.Current.Set` | `scope` | `App.ICommand` |
| `IoC.Scope.Current.Clear` | – | `App.ICommand` |
| `IoC.Scope.Parent` | – | родительский скоуп |

## B. Базовые фабрики, хранилища, контексты

| Ключ | Аргументы | Результат | Кто регистрирует |
|---|---|---|---|
| `Factories.Exception` | – | `IExceptionFactory` | `…ExceptionFactory` |
| `Factories.GameItem` | – | `IGameItemFactory` | `…GameItemFactory` |
| `Factories.GameWorld` | – | `IGameWorldFactory` в области сервера | `RegisterIoCDependencyGameWorldFactory` |
| `Contexts.GameWorld` | – | `IGameWorld` в области партии | `RegisterIoCDependencyGameWorld` |
| `Storages.GameItem` | – | `IGameItemStorage` (текущей игры) | `…GameItemStorage(storage)`, `…BattleContext` |
| `Plugins.Movement.Velocity` | `IGameItem` | `Vector` | `MovementPlugin` |
| `Factories.Projectile` | – | `IProjectileFactory` | `…ProjectileFactory` (стрельба) |

## C. Кодогенерация

`RegisterIoCDependencyGameRuleAdapter` использует штатный ключ `GeneratedNames.AdapterDependency(typeof(TView))`. Один аргумент `IGameItem`, результат `TView`. `GameRuleAdapterModule` подключает регистрацию в серверном скоупе после встроенных адаптеров. [Внешние адаптеры](15-game-rule-extensions.md)

| Ключ | Результат | Кто |
|---|---|---|
| `CodeGeneration.CommandFinder` | `ICommandFinder` | `…CodeGeneration` |
| `CodeGeneration.AdapterSourceBuilder` | `IAdapterSourceBuilder` | то же |
| `CodeGeneration.StrategySourceBuilder` | `IStrategySourceBuilder` | то же |
| `CodeGeneration.SourceCompiler` | `ISourceCompiler` | то же |

Сгенерированные ключи (`M(T)` = `FullName` с `.`/`+` → `_`):

| Ключ | Аргументы | Результат |
|---|---|---|
| `Adapters.M(IFoo)Adapter` | `IGameItem` | адаптер, реализующий `IFoo` |
| `Adapters.ByKind.InstallForGame` | – | `Action`, устанавливающий выбор адаптеров по виду в текущем скоупе игры |
| `Commands.M(FooCommand)` | `IGameItem` | `FooCommand` вокруг адаптера |
| `Properties.M(IView).M(IDeclaring).Prop` | `IGameItem` | значение свойства |
| `Properties.M(IView).M(IDeclaring).Prop.Set` | `IGameItem, object` | `Platform.Runtime.ICommand` (`SetPropertyCommand`) |

Хелперы: `GeneratedNames.CommandDependency(typeof(X))`, `AdapterDependency(typeof(I))`, `PropertyDependency(view, propertyInfo)`.

## D. Действия, макро, контекстные команды

| Ключ | Аргументы | Результат | Кто |
|---|---|---|---|
| `Commands.Macro` | `Platform.Runtime.ICommand...` | `MacroCommand` | `…MacroCommand` |
| `Commands.Action` | `string action, IGameItem item` | макро по `<action>.Config` | `…ActionComposition` |
| `Commands.ContextAction` | `string action, ICommandContext ctx` | макро с контекстом | `…ContextActionComposition` |
| `<Action>.Config`, `Specs.<Action>` | – | `string[]` шагов | `…ActionConfigurations(dir)` |
| `Context.Xxx` (любой `depKey`) | `ICommandContext` | `Platform.Runtime.ICommand` | `…ContextCommand`, `…RefuelContextCommand`, `…DamageContextCommand`, `…CollisionContextCommand` |

Файлы действий (`Config/`): `Movement`, `Rotation`, `Shooting`, `Refuel`, `Hit` (последний — в ветке damage).

## E. Столкновения

| Ключ | Аргументы | Результат |
|---|---|---|
| `Plugins.Collisions.PairDetector` | – | `ICollisionPairDetector` для двух объектов и их путей |
| `Plugins.Collisions.FrameDetector` | – | `IFrameCollisionDetector` для отбора кандидатов и контактов кадра |
| `Plugins.Collisions.Reactions` | – | `IEnumerable<ICollisionReaction>` в порядке, заданном пакетом партии |
| `Plugins.Collisions.Damage`, `Plugins.Collisions.Destroy`, `Plugins.Collisions.Knockback` | – | `ICollisionReaction`, которую предоставляет соответствующий пакет партии |
| `Plugins.Collisions.MutualDestroy` | – | `ICollisionReaction` из `CollisionMutualDestroyPlugin` в скоупе партии. Использует `Plugins.Battle.ShipClassifier` для обоих участников контакта |

Детекторы для кадра и пары регистрирует `CollisionPlugin`.

Выбранный пакет реакции регистрирует свой сервис и порядок в области партии через `RegisterOrder`. При каждом контакте обработчик разрешает цепочку и выполняет первую команду, которую она вернёт.

`ShipCollisionsPlugin` добавляет в `Battle.CollisionFrame` шаг `Plugins.Collisions.ShipContacts`. Шаг принимает `WorldCollisionFrame`, использует `IFrameCollisionDetector` и применяет реакцию партии к каждой паре кораблей один раз за кадр.

## F. Игра, сообщения, маршрутизация, сервер

| Ключ | Аргументы | Результат | Кто |
|---|---|---|---|
| `Games.Quantum` | – | `IQuantum` | `…GameQuantum(duration[, TimeProvider])` |
| `Games.Create` | `string id` | `IManagedGame` (своя игра и скоуп) | `…ManagedGames` (на базе `…Game`) |
| `Games.Queue` | – | новый `IGameQueue` | `…Game` |
| `Games.Runner` | `IGame, IServerThread`, для управляемой партии дополнительно `Func<bool>` | `IGameRunner` | `…GameRunner` |
| `Games.Post` | `IGameRunner, Platform.Runtime.ICommand` | `PostToGameCommand` | то же |
| `Games.Registry` | – | `IGameRegistry` | `…Messages` |
| `Games.Start` | `string gameId` | `IGameHost` | то же |
| `Games.StartRestored` | `IManagedGame` | управляемый хост восстановленной игры | `…ManagedGames` |
| `Messages.Parser`, `Messages.Receiver` | – | `IMessageParser`, `IMessageReceiver` | `…Messages` |
| `Messages.Command.<имя>` | `IMessage` | `Platform.Runtime.ICommand` | **приложение** (протокол команд); `CreateItem` регистрирует `…GameItems` |
| `Messages.Interpreter` | – | `IMessageInterpreter` (с учётом декораторов) | `…ManagedGames` |
| `Messages.Decorate` | `Func<IMessageInterpreter, IMessageInterpreter>` | новый интерпретатор | то же |
| `Messages.Whitelist` | – | `ICommandWhitelist` | `…CommandWhitelist(names)` |
| `Messages.Authenticate` | `IMessage, PlayerIdentity` | `IAuthenticatedMessage` | `…JwtAuthentication` |
| `Routing.Ring` | – | `IConsistentHashRing<IServerThread>` | `…Routing(replicas[, hash])` |
| `Routing.Thread` | `string gameId` | `IServerThread` | `…Routing`; при ограничении нагрузки заменяется `…BoundedLoadRouting` |
| `ServerThreads.Create` | – | `IServerThread` (не запущен) | `…ServerThread` или `…PriorityThreads(capacity)` |
| `ServerThreads.ExceptionHandler` | – | `IExceptionHandler` | `…ServerFoundation` (отложенный), затем `…ThreadErrorHandling` |
| `Commands.HardStop`, `Commands.SoftStop` | `IServerThread` | `Platform.Runtime.ICommand` | `…ServerThread` |
| `Server.Instance` | – | `IServer` | `…Server(threadCount)` |
| `Server.Start`, `Server.SoftStop`, `Server.HardStop` | – | `Platform.Runtime.ICommand` | то же |

## G. Предметы и снимки

`Game.Input.Facade` разрешается без аргументов и возвращает `IGameInputFacade`. Ключ регистрирует `RegisterIoCDependencyGameSnapshot` в серверном IoC-скоупе. HTTP-хост передаёт тот же фасад, который использует при чтении правил. [Выбор формата](18-game-input-facade.md)

| Ключ | Аргументы | Результат | Кто |
|---|---|---|---|
| `Items.Create` | `string kind, string id, IEnumerable<KeyValuePair<string,object>>` | `IGameItem` (создан и положен в хранилище) | `…GameItems` |
| `Items.KindDefinitions` | – | `IItemKindDefinitions`, поиск описания по имени вида | `RegisterIoCDependencyItemKindDefinitions`, скоуп сервера после настройки кодеков |
| `Items.Creator` | без аргументов | `IItemCreator`, использующий фабрику и хранилище текущей игры | `…GameItems`, разрешается в скоупе игры |
| `Serialization.Codec`, `Serialization.CodecRegistry` | – | `IValueCodec` / реестр типов | `…GameSnapshot` |
| `Serialization.CommandSerializers` | – | список `ICommandSerializer` | то же |
| `Serialization.BindMessageInterpreter` | – | `Action<IMessageInterpreter>` | внутренняя связь между регистрацией снимков и регистрацией управляемых игр в скоупе сервера |
| `Serialization.Schema.<kind>` | – | `string[]` свойств вида | `…ItemKind(kind, свойства)` |
| `Games.Snapshot` | `IGame, Action<string>` | `Platform.Runtime.ICommand` (результат — в приёмник) | `…GameSnapshot` |
| `Games.Restore` | `string json` | `IGame` | то же |

## H. Управляемые игры, перенос, ребаланс

| Ключ | Что это | Кто |
|---|---|---|
| `Server.Games` | `GameRuntime` — фасад управления играми | `…ManagedGames` |
| `Server.GameRegistry`, `Server.LifecycleGate`, `Server.RestoreGame`, `Server.GameHostFactory` | внутренние сервисы runtime | то же |
| `Server.SnapshotAndStop`, `Server.Restore`, `Commands.Server.SnapshotAndStop` | снимок всех игр с остановкой; восстановление | то же |
| `Snapshots.Memory` | хранилище снимков в памяти | то же |
| `Games.TransferBufferCapacity` | `int` — размер буфера переноса | `…GameTransfer(capacity)` |
| `Games.Transfer`, `Server.Remote` | перенос игры; представление этого сервера как `IRemoteServer` | `…GameTransfer` |
| `Server.AddThread`, `Server.Rebalance` | добавить поток с ребалансом; только ребаланс | `…Rebalancing` |
| `Server.RemoveThread` | `string threadId` — удалить поток | `…ThreadRemoval` |

## I. Ошибки и безопасность

`Errors.NamedActions` без аргументов возвращает серверный диспетчер `NamedErrorActions`. Он регистрируется в `ServerComposition` после сборки модулей. [Именованные реакции](17-named-error-actions.md)

| Ключ | Результат | Кто |
|---|---|---|
| `Errors.Policy` | `IErrorPolicy` | `…ErrorPolicy(rules, log)` |
| `Errors.Log` | `ILog` | то же |
| `Auth.Validator` | `IPlayerTokenValidator` | `…JwtAuthentication(issuer, audience, secret)` |
| `Auth.AccessRule.<имя>` | `IAccessRule` (`existing-owner`, `new-owner`, свои) | `…AccessRules` |
| `Auth.CommandRules` | `IPlayerCommandRules` | `…PlayerAuthorization` |
| `Authorization.Policy`, `Factories.AuthorizedAction`, `Commands.AuthorizedAction` | объектная авторизация | `…AuthorizedActions(policy)` |

## J. Тики и шаг мира

| Ключ | Аргументы | Результат |
|---|---|---|
| `GameTicks.Step` | – | `ICommand` одного тика мира |
| `GameTicks.Create` | `ICommandReceiver receiver` | `LongOperationCommands` с командами `Start` и `Stop` |
| `Tick.Config` | – | Список ключей фаз из `Tick.config` в порядке выполнения |
| `World.CheckCollisions` | `IReadOnlyCollection<IGameItem> items` | `ICommand` проверки столкновений для текущего тика |
| `Plugins.Movement.SingleStepPaths` | – | `WorldMovementSegments`, журнал одиночных отрезков в скоупе боя, регистрируется `SingleStepPathsPlugin` |
| `World.Movement.WritePosition` | `IGameItem`, запрошенный `Vector`, команда записи | `ICommand` записи позиции по правилам движения боя |
| `World.Movement.RecordPath` | `IGameItem`, `MovementSegment` | `ICommand` записи отрезка для переиспользующих его механик |
| `World.State.HasPendingPath` | – | `Func<IGameItem, bool>`, которую штатное автоматическое движение использует для пропуска уже перемещённых объектов |
| `World.Collisions.CheckFrame` | `WorldCollisionFrame` | `ICommand`, применяющая правила коллизий к заданному кадру |

`RegisterIoCDependencyGameTicks` регистрирует обе операции на сервере. Разрешайте их в скоупе партии. Для отдельной игры тот же компонент можно зарегистрировать с её поставщиками фаз и аргументов.

Команда тика читает `GamePlugins.TickPhases` и `GameTicks.Arguments` один раз за шаг. Штатный бой связывает тик с макрокомандой через `RunTick` и передаёт всем её шагам один свежий список объектов. Ключ каждой открытой макрокоманды разрешается в `ICommand` с аргументами своего контракта.

Игровой модуль объявляет состав тика через `RegisterMacroStep`. Коллизии подключаются командой к макрокоманде тика.

## K. Порядок регистрации

Для сервера всё делает `ServerComposition.Create`:
1. `InitCommand` → новый скоуп.
2. **Foundation**: фабрика исключений, фабрика контекста боя, фабрика предметов, квант, игра, отложенный обработчик исключений потока, потоки (приоритетные или обычные), маршрутизация, раннер игры, сообщения, сервер.
3. **Runtime**: снимки (`GameSnapshot`), предметы (`GameItems`), виды предметов из `ItemKinds`, управляемые игры, перенос, ребаланс, ограничение нагрузки (если задан `LoadTolerance`), удаление потока.
4. **Security**: JWT, белый список, правила доступа.
5. `configureCommands` — регистрация `Messages.Command.<имя>` приложением.
6. **Policies**: права игроков (после правил доступа, поэтому они уже есть), политика ошибок, обработка ошибок потока.

Для игровых действий: `CodeGeneration` → `GeneratedStrategies…` → `Macro` → `ActionComposition`/`ContextActionComposition` → `ActionConfigurations(dir)` → `Context.*`-команды. Ключи шагов должны существовать к моменту `Resolve`, а не к моменту регистрации.

⚠ `RegisterIoCDependencyServer` и `ManagedGames` запоминают **текущий** скоуп на момент `Execute()`: потоки, игры и стоп-команды создаются внутри него.

## L. Правила отдельной партии

`RegisterIoCDependencyRuleCommand` публикует фабрику шага под ключом `GameRules.Steps.<имя>.Factory`. Она принимает аргументы композиции и возвращает игровую `ICommand`. Для существующей игровой регистрации можно использовать `FromExisting(key)`.

При старте партии её `<Action>.Config` возвращает упорядоченный массив ключей `GameRules.Steps.<имя>.Create`. Каждый такой ключ обращается к фабрике в текущем скоупе при сборке действия. Фабрику можно добавить после согласования. Согласованные определения записываются в `extensions.actionRules` снимка и восстанавливаются через `Serialization.RestoreExtension.actionRules` до загрузки очереди команд.

В скоупе игры `GameRules.ParameterValues` возвращает согласованные JSON-значения. Настраиваемая фабрика читает `commands.<имя шага>` и передаёт в команду типизированные настройки. `GameRules.ObjectBindings` хранит привязки свойств адаптеров, построенные по серверной схеме. Чтение свойства выбирает стратегию по `Kind` предмета. При отсутствии привязки применяется исходная стратегия.

`Messages.Command.FleetOrder` принимает `IAuthenticatedMessage` и создаёт отложенное действие. В скоупе согласованной партии `Factories.AuthorizedAction` использует её дерево прав. В хосте для игр без состава лобби действует политика отказа.

`Auth.ItemPermissions` возвращает `IPlayerItemPermissions`, используемый также в конвейере авторизации сообщений. Для дополнительных ролей `FleetOrder` фабрика проверяет допуск к идентификаторам через этот контракт. Дерево прав проверяется для каждого объекта команды до вызова `Commands.ContextAction`.

`Games.Activate` возвращает фабрику запуска и приостановки тика. Боевые пакеты подключают шаги к макрокомандам `Battle.BeforeMovement`, `Battle.Movement`, `Battle.Collisions` и `Battle.AfterCollisions`. Они получают `IReadOnlyCollection<IGameItem>`. `BattleServices.CurrentProgress` возвращает функцию чтения текущего состояния боя на потоке игры.

| Ключ | Аргументы | Результат | Регистрация |
|---|---|---|---|
| `Battle.Rules.Restored` | без аргументов | JSON состояния правил | серверная регистрация с пустым состоянием, переопределяется в скоупе восстанавливаемого боя |
| `Battle.Rules.Save` | без аргументов | функция сохранения состояния правил | `RegisterIoCDependencyBattleRules`, скоуп боя |

`Serialization.RestoreExtension.<имя>` принимает JSON расширения. Если после загрузки предметов нужно восстановить связанное с ними состояние, поставьте команду через `Serialization.AfterRestoreItems` (`ICommandReceiver`) при выполнении расширения. Она запустится до сохранённых приказов. `actionRules` использует этот механизм для траекторий, активного движения и возраста снарядов.

Модуль регистрирует чтение раздела через `RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(name, restore)` в скоупе сервера. Запись подключается через `RegisterSave(name, capture)` в скоупе партии, в том числе при создании её состояния после восстановления. Функция записи возвращает JSON раздела или `null`, если сохранять нечего. `Serialization.ExtensionWriters` хранит записи одной партии. При восстановлении существующий раздел `actionRules` применяется перед именованными разделами модулей.

## M. Длительные операции

| Ключ | Аргументы | Результат | Регистрация |
|---|---|---|---|

Вызовите регистрацию явно в выбранном скоупе перед разрешением ключа. Каждое разрешение создаёт отдельную операцию. Для запуска и остановки используйте команды из одной пары. Передайте приёмник, связанный с очередью этой игры.

### Длительное движение

| Ключ | Аргументы | Результат | Регистрация |
|---|---|---|---|
| `Movement.Start`, `Movement.Stop` | `IGameItem item` | `ICommand`, изменяющая активность движения | `MovementPlugin`, скоуп партии |
| `Error.Recovery` | `string gameId` | `IErrorRecovery` с политикой сервера для указанной игры | `RegisterIoCDependencyErrorPolicy` |

Команды управления выполняются в скоупе игры на её потоке. Активные движения сохраняются в `extensions.pluginState.activeMovement`. Траектории записывает скоуп боя через сгенерированный сеттер `IMoving.Position`.

Сгенерированные сеттеры создают команды записи через общую фабрику `CodeGeneration.PropertyWriter`. В скоупе боя фабрика добавляет учёт траектории для свойства, объявленного в `IMoving`, включая унаследованный сеттер в производном адаптере.

## N. Проекции и часы партии

| Ключ | Результат | Регистрация |
|---|---|---|
| `GameProjections.State` | `Func<PlayerIdentity, JsonObject?>` для `/games/{id}/state` | Игровой пакет через `RegisterService`, скоуп партии |
| `GameProjections.Result` | `Func<PlayerIdentity, JsonObject?>` для `/games/{id}/result` | Игровой пакет через `RegisterService`, скоуп партии |
| `GameProjections.ProgramTurn` | `Func<PlayerIdentity, JsonObject?>` для входных данных программы игрока | Игровой пакет через `RegisterService`, скоуп партии |
| `GamePlugins.ItemCreation` (`GamePluginDependencies.ItemCreation`) | `Func<string, bool>` для допуска к созданию вида предмета игроком | Игровой пакет, скоуп партии |
| `Plugins.Battle.VictoryTracker` (`VictoryDependencies.Tracker.Key`) | Необязательный `IRestorableBattleProgressTracker` без аргументов | Один пакет условий победы, скоуп партии. Регистрируется до инициализации `battle-v1` |
| `Plugins.Battle.Outcome` (`BattleMechanicDependencies.Outcome`) | `Func<BattleOutcome?>` | `BattleRulesPlugin`, скоуп партии |
| `Plugins.Battle.Clock` (`BattleMechanicDependencies.Clock.Key`) | `IBattleElapsed`. В режиме программ возвращает нулевую длительность, для игровых механик используйте `ISimulationClock` | `BattleClockModule`, скоуп партии |
| `Plugins.Battle.ClockControl` | Внутренний `IBattleClock` без аргументов для запуска, паузы и восстановления часов | `BattleClockModule`, скоуп партии. Общий экземпляр с `Plugins.Battle.Clock` |
| `Plugins.Battle.Rounds` | `IBattleRounds` с номером раунда и признаком пошагового режима | `BattleRulesPlugin`, скоуп партии |
| `Plugins.Battle.SimulationClock` (`SimulationDependencies.Clock.Key`) | `ISimulationClock` для чтения номера тика, позиции и размера раунда | `BattleRulesPlugin`, скоуп партии, без аргументов |
| `GamePlugins.Parameters.Simulation.TicksPerRound` | `JsonElement` с положительным целым числом, по умолчанию 1 | `GamePluginScope` при подключении правила из `BattleRulesPlugin`, скоуп партии, без аргументов |
| `Plugins.Battle.RoundControl` | `IBattleRoundControl` для разрешения одного полного раунда | `BattleRulesPlugin`, скоуп партии |
| `Plugins.Battle.TurnDriven` | `Func<bool>` для объявления режима, в котором начало раунда требует разрешения | Пакет оркестрации раундов, скоуп партии |
| `Plugins.AutomaticPrograms.Battle` | `AutomaticProgramBattle` для записи и восстановления программ | `AutomaticProgramBattleMechanic`, скоуп партии, без аргументов |
| `Plugins.AutomaticPrograms.SessionBattle` | `SessionAutomaticProgramBattle` для тика и приостановки сеансов | `AutomaticProgramBattleMechanic`, скоуп партии, без аргументов |
| `Plugins.AutomaticPrograms.HumanOrders` | Состояние приёма одного приказа человека на раунд | `AutomaticProgramBattleMechanic`, скоуп партии, без аргументов |

Эти сервисы разрешаются без аргументов. Три проекции вызываются на потоке партии и получают аутентифицированного игрока. Для часов боя используйте типизированный ключ из `BattleContracts.dll`. [Проекции состояния, результата и хода](16-state-sections.md).

При каждом вызове планировщика активной игры `Battle.Maintenance` проверяет прерывание. На границе раунда `Battle.RoundOrders` проверяет готовность приказов. Пока программы не ответили, движение и коллизии пропускаются. Одно разрешение открывает все тики раунда. Между ними сервер не запрашивает приказы. Для записи позиции в конце шага используйте `Battle.Tick` после `Plugins.Battle.ResolveOutcome` и проверяйте изменение номера тика. [Пример настройки](19-plugin-composed-battle.md#раунды-программ-и-тики-симуляции).

## Исполнение внутреннего действия

Ключ `Transactions.ExecuteAction` без аргументов возвращает `Action<Action>` в скоупе игры. Его регистрирует `RegisterIoCDependencyActionTransactions` при применении разрешённого правила. Плагин обращается через `IGamePluginServices.ExecuteAction`. Создавайте команду внутри делегата, чтобы зависимости разрешились в области транзакции. При выключенных транзакциях ключ отсутствует и штатный адаптер исполняет действие напрямую.

## Расписание метеоритов

Внутренний ключ `Plugins.Meteors.Schedule` без аргументов возвращает `IMeteorSchedule` в скоупе партии. Его регистрирует `MeteorsPlugin` при подключении пакета. Для автоматической партии или явного `intervalRounds` используется `IBattleRounds`. Старый режим использует `IBattleElapsed`. При активации поле планирует первое появление, а при восстановлении сохраняет ранее назначенный срок. [Формат настроек и снимка](14-meteors.md).

### Этапы сборки пакетов

Ключи `GamePlugins.Build.Before.<имя>` и `GamePlugins.Build.After.<имя>` регистрирует `RegisterIoCDependencyPluginBuildStep` в родительской области. Без аргументов возвращают `IGamePluginBuildStep` для одной сборки. Фабрики вызываются в области кандидата по порядку имён внутри соответствующей фазы. [Порядок и ограничения](19-plugin-composed-battle.md#этапы-сборки-игровой-конфигурации).


## Замена проверки токена

Ключи Auth.Validator и Messages.Authenticate регистрирует RegisterIoCDependencyPlayerAuthentication в области сервера при установке политик безопасности. Первый возвращает переданный IPlayerTokenValidator без аргументов, второй принимает IMessage и PlayerIdentity и возвращает IAuthenticatedMessage только для совпадающей партии. Прежняя регистрация RegisterIoCDependencyJwtAuthentication делегирует этой команде после создания адаптера.

### Версионные разделы снимка

Для новых разделов модуль создаёт SnapshotSection("score", 2, required: true). RegisterSave(Func<JsonNode>) вызывается в скоупе игры и добавляет запись в Serialization.ExtensionWriters. RegisterRestore(Func<int, JsonNode, ICommand>) регистрирует в скоупе сервера стратегию Serialization.RestoreExtension.$section:score. Аргумент стратегии — JSON оболочки, результат — команда модуля для восстановления. Подключите читатель до вызова Restore. При повторном сохранении читатель должен заново установить запись в скоупе восстановленной игры.

В extensions ключи с префиксом $section: зарезервированы для оболочек с положительной целой version, логическим required и непустым в смысле null значением data. Читатель получает сохранённую версию и данные. Миграции и отказ от неподдерживаемой версии определяет модуль. Без читателя обязательная секция прерывает восстановление, необязательная пропускается и исчезает при следующем сохранении. Повреждённая оболочка отклоняется в обоих случаях. Для прежних имён сохраняется прямой формат RegisterIoCDependencyGameSnapshotExtension.

## Модули приказов

`GamePlugins.OrderModules` разрешается без аргументов в `IReadOnlyList<IGameOrderModule>`. В серверной области `RegisterIoCDependencyGameOrders` выполняет начальную регистрацию каждого модуля в порядке DI и публикует список. Список может быть пустым. При автономной сборке без ключа этап привязки пропускается.

`GamePlugins.AllowsAction` возвращает `Func<string, bool>`. В области плана предикат проверяет имя по согласованному набору действий. Перед вызовом `IGameOrderModule.Bind` его устанавливает `PluginActionsStep`. Модуль получает пакеты, участников и доступные действия. Привязка выполняется и при восстановлении области. Регистрация обработчиков и данных конкретной партии должна происходить внутри этой области.
