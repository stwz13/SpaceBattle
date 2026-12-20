# 03. Справочник по модулям

BattlePresentationPlugin публикует проекции штатного боя. Архив и адаптеры прежнего HTTP API находятся в BattlePresentationHost. [Сборка партии из DLL](19-plugin-composed-battle.md).

Движение, поворот, стрельба, заправка, столкновения, урон и исход боя подключаются из выбранных DLL. [Сборка партии из DLL](19-plugin-composed-battle.md).

Для каждого модуля: файлы → контракт → обязательные свойства → исключения → тесты.
Пути — от `SpaceBattle/SpaceBattle.Lib/`, тесты — от `SpaceBattle/SpaceBattle.Tests/Tests/`. Общая картина — [02-architecture.md](02-architecture.md), ключи — [04-ioc-keys.md](04-ioc-keys.md). Где модуль лежит по веткам — [01-branches.md](01-branches.md).

Имена команд определяют ключи `Commands.<M(тип)>` (точки в имени типа → `_`).

---
## Часть A. Игровые команды

### 3.1 Инфраструктура

| Тема | Файлы |
|---|---|
| Интерфейсы | `Interfaces/{ICommand,IGameItem,IGameItemFactory,IGameItemStorage,IGameWorld,IGameWorldFactory,ICommandContext,IExceptionFactory}.cs` |
| Объекты | `GameItems/GameItem.cs`, `Storages/GameItemStorage.cs`, `Factories/*`, `Contexts/{GameWorld,CommandContext}.cs` |
| Значения | `ValueObjects/{Vector,Angle,VelocityCalculation}.cs` |
| Команды | `Commands/{MacroCommand,SetPropertyCommand}.cs` |
| Кодогенерация | `Builders/*`, `Compilers/RoslynSourceCompiler.cs`, `Finders/CommandFinder.cs`, `Inspectors/InterfaceInspector.cs`, `Utilities/{GeneratedNames,CSharpTypeName}.cs`, `Registration/GeneratedStrategyRegistration.cs`, `Dependencies/Dependency.cs` |
| Действия | `Strategies/{ActionCompositionStrategy,ActionConfigurationStrategy}.cs` и регистрации `…ActionComposition`, `…ContextActionComposition`, `…ActionConfigurations`, `…ContextCommand`, `…MacroCommand` |

Тесты: `GameItemFactoryTests`, `GameItemStorageTests`, `BattleContextTests`, `CodeGeneratorTests`, `ActionCompositionTests`, `ContextActionCompositionTests`, `MacroCommandTest`, `VectorTest`, `AngleTest`.

Нюансы:
- `GameItemStorage.Add` с повторным ключом → `ArgumentException`; `Get` несуществующего → `KeyNotFoundException`; `GetSnapshot()` возвращает копию.
- `GameItemFactory.Create(props)` копирует словарь.
- `RegisterIoCDependencyComputedVelocity`: `Vector(round(speed·cos θ), round(speed·sin θ))`, округление от нуля; `speed < 0` → `ArgumentOutOfRangeException`; переполнение → `OverflowException`. Для `Angle(1)` и `speed = 10` получается `(7, 7)`.
- `RegisterIoCDependencyContextCommand(depKey, commandKey, role)` регистрирует ключ, который берёт из `ICommandContext` предмет роли и резолвит `commandKey` с ним; `depKey` и `commandKey` должны различаться.
- `Vector.operator +` с разной размерностью → `ArgumentException`.
- `IMessageCommand` открывает сообщение штатным сериализаторам. Для квитанций `ITrackedOrderMessage` дополнительно предоставляет идентификатор приказа.

### 3.2 Движение и топливо

| | |
|---|---|
| Команды | `MoveCommand(IMoving)`: `Position += Velocity`; `CheckFuelCommand(IFuelCheckable)`: `Fuel < FuelConsumption` → `InvalidOperationException("Not enough fuel to move.")`; `BurnFuelCommand(IFuelBurnable)`: `Fuel -= FuelConsumption` |
| Интерфейсы | `IMoving{Position get/set, Velocity get}`, `IFuelCheckable{Fuel, FuelConsumption}`, `IFuelBurnable{Fuel get/set, FuelConsumption}` |
| Действие | `Config/Movement.config`: Check → Move → Burn (порядок важен) |
| Вызов | `Ioc.Resolve<Platform.Runtime.ICommand>("Commands.Action", "Movement", ship)` |
| Свойства предмета | `Position`, `Velocity` либо (`Speed` + `Direction` при `MovementDependencies.ComputedVelocity`), `Fuel`, `FuelConsumption` |
| Тесты | `MovementTests`, `MoveCommandTests`, `FuelCommandTests`, `MovementComputedVelocityTests` |

Если топлива не хватает, проверка прерывает макрокоманду до записи позиции. Переполнение координаты тоже прерывает шаг до записи позиции. Если поздний шаг настраиваемой макрокоманды падает, откат уже выполненных шагов требует включённых транзакций.

В бою `WorldMovement` выбирает, какие объекты двигаются на общем тике. Приказы `StartMovement` и `StopMovement` используют одну пару команд на объект из `Movement.CreateOperation`. Разовый приказ и длительный шаг выполняют одну композицию `Movement`. `RegisterIoCDependencyMovementTracking` подключает запись траектории к генерируемому сеттеру `IMoving.Position`. Тесты `BattleResultHttpTests` проверяют старт, возобновление после снимка, остановку и фактические участки.

### 3.3 Вращение

`RotateCommand(IRotating)`: `Direction += AngularVelocity` (по модулю 8). `IRotating{Direction get/set, AngularVelocity get}`. Действие `Rotation` (`Config/Rotation.config`).

### 3.4 Дозаправка

`RefuelCommand(IRefuelTarget target, IRefuelSource source)`: `amount = min(source.RefuelAmount, source.FuelReserve)`; `target.Fuel += amount`; `source.FuelReserve -= amount` (отдаёт остаток, а не падает).
`IRefuelTarget{Fuel get/set}`, `IRefuelSource{FuelReserve get/set, RefuelAmount get}`.
`RegisterIoCDependencyRefuelContextCommand(depKey, targetRole, sourceRole)` (роли должны различаться). `Config/Refuel.config` = одна строка `Context.Refuel`; вызов — `Commands.ContextAction` с `CommandContext({Target: ship, Source: tanker})`. Для адаптеров нужен `GeneratedStrategiesWithAdapters([asm], [typeof(IRefuelTarget), typeof(IRefuelSource)], [])`.

Дозаправка и урон используют [публичную регистрацию парных команд](07-playbook.md#5-команда-над-двумя-предметами-по-образцу-дозаправки--урона). Пакет передаёт типы адаптеров, имена ролей и функцию создания команды. Внутренний класс регистрации остаётся в библиотеке. Расширять `InternalsVisibleTo` для такой команды не требуется.

### 3.5 Стрельба

| | |
|---|---|
| Команда | `ShootCommand(IShooting)` |
| Интерфейс | `IShooting{Position, Direction, ProjectileSpeed, ProjectileDamage, Ammo get/set, ProjectileFactory, Storage, ExceptionFactory}`; последние три приходят через `ShootingDependencies.All`, а не из свойств предмета |
| Фабрика | `ProjectileFactory(IGameItemFactory, Func<IGameItem,Vector>)`, ключ `Factories.Projectile` |
| Действие | `Config/Shooting.config` = `Commands.SpaceBattle_Lib_ShootCommand` |
| Ошибки | `Ammo <= 0` → `InvalidOperationException("Not enough ammunition to shoot.")`; в фабрике: `ArgumentNullException`, `ArgumentOutOfRangeException` (скорость/урон < 0), `ArgumentException` (`position.Dim != 2`) |
| Тесты | `ShootingTests`, `ProjectileFactoryTests` |

Фабрика создаёт снаряд со стартовой позицией и рассчитанным вектором `Velocity`. Выстрел кладёт его в хранилище и списывает одну единицу `Ammo`. Тик выполняет `ProjectileFlight` через генерируемый `IMoving`, по умолчанию со стартовым вектором. Принятое правило `objects.Projectile.speed` имеет приоритет над этим вектором. Попавшие снаряды и снаряды с исчерпанным сроком полёта удаляет `ProjectileLifetime`.

### 3.6 Столкновения

Штатная композиция использует `GeneratedCollisionCatalog` плагина коллизий. Каталог выбирает дерево по видам и ориентациям объектов, а дерево возвращает время первого контакта двух отрезков. Формы и запуск генератора описаны в [руководстве по плагинам](19-plugin-composed-battle.md#формы-объектов-и-подготовка-коллизий).

Для файлов формата `*.collisions` в плагине также сохранены `CollisionFile`, `CollisionTree` и `RegisterIoCDependencyCollisions`.
- Ошибка формата строки → `FormatException("Line N: expected 4 integers …")`. Каталог без таблиц → `DirectoryNotFoundException`. Несуществующее дерево → исключение IoC «not found».
- Дерево строится лениво и кэшируется: повторный `Resolve` возвращает тот же объект.
- Контекстная команда: двое по ролям + дерево + имя последствия (`ContextAction`).
- `CollisionCandidateIndex` строит две сетки из областей перемещения кадра и возвращает пары с фактическим смещением хотя бы одного участника. Он сохраняет порядок целей и источников и исключает повтор одного кандидата из нескольких ячеек.
- `CollisionTree` при построении вычисляет запас для пространственного отбора. Для произвольного `ICollisionIndex` без известных границ используется перебор движущихся пар. Для пользовательского `IProjectileCollisionDetector` сохраняется штатный путь передачи целей, предусмотренный его контрактом.
- Тесты (в ветках collisions/damage): `CollisionFileTests`, `CollisionTreeTests`, `CollisionCommandTests`, `CollisionRegistrationTests`, `CollisionContextCommandTests`.

### 3.7 Урон

`ApplyDamageCommand(IDamageTarget{Health get/set}, IDamageSource{Damage})`, `DestroyIfDeadCommand(IDestructible{Health, Destroyed get/set})`, `RegisterIoCDependencyDamageContextCommand(depKey, targetRole, sourceRole)`. `Config/Hit.config` = `Context.ApplyDamage`, `Context.DestroyIfDead`.
Полная сборка попадания: `RegisterIoCDependencyCollisionContextCommand("Commands.Hit.Collision", "Collisions.Ship-Torpedo", "Target", "Source", "Hit")`.

### 3.8 Тики и шаг мира

| Класс | Роль |
|---|---|
| `GameTickCommand` | Выполняет макрокоманду, предоставленную текущими настройками игры, и вызывает обработчик успешного завершения тика. |
| `RegisterIoCDependencyGameTicks` | Подключает команду одного тика и длительную операцию для её повтора. |

| `WorldMovementSegments` | Хранит фактические начальные и конечные позиции для одного интервала тика в скоупе игры. |
| `CheckWorldCollisionsCommand` | Выбирает активные цели и источники из снимка объектов. Для каждой пары вызывает существующий `CollisionCommand` с относительным вектором пройденного участка. |
| `CollisionPlugin` | Подключает кадр путей объектов и предоставляет общий детектор контактов и отбор пар двумя сетками. |

Фаза `World.AdvanceMovement` выполняет длительные шаги и полёт. Механика путей передаёт правилам `WorldCollisionFrame`. Правило из плагина стрельбы запрашивает контакты через `IFrameCollisionDetector`, проверяет актуальность кандидата и разрешает одну попытку применения `Hit` на снаряд за подшаг. Контакты одного источника идут по времени с сохранением порядка целей при равенстве. Штатный `Hit` уничтожает цель при нулевом здоровье.

Действие последствия получает участников в ролях `Target` и `Source`. Фаза проверяет направленные пары разных объектов и пропускает уничтоженные объекты.

Шаг движения и обработка попадания используют политику ошибок игры. Ошибка самой фазы передаётся исполнителю команд и завершает текущий запуск тиков.

### 3.9 Объектная авторизация (`Authorization/*`)

| Класс | Роль |
|---|---|
| `AccessAreaTree` | дерево областей: `Add(area, parent?)`, `Move(area, parent?)`, `GetPath(area)`; перенос области ниже самой себя запрещён |
| `ObjectAccessAreas` | привязка предмета к области (по ссылке): `Bind`, `Unbind`, `FindArea` |
| `AccessGrantStore` | выданные разрешения (субъект, действие, область) |
| `InheritedGrantRule` | `Allow`, если разрешение выдано в области предмета или любой родительской; иначе `Abstain` |
| `AuthorizationPolicy` | `IsAllowed(subject, action, item)`: любой запрет — запрет; нужен хотя бы один `Allow` |
| `AuthorizedActionCommand`, `AuthorizedActionFactory` | выполнить действие, если разрешено, иначе вызвать обработчик отказа |

Ключи: `Authorization.Policy`, `Factories.AuthorizedAction`, `Commands.AuthorizedAction(subject, action, item)`. Субъект должен быть **доверенным** (из проверенного токена); к `Authentication/*` не привязано.

---
### Длительные операции

| Компонент | Назначение |
|---|---|
| `LongOperationFactory`, `LongOperationCommands` | Фабрика получает шаг и приёмник команд. Результат содержит связанные команды `Start` и `Stop` для одной операции. |
| `RepeatingOperation` | Связывает команды запуска и остановки с одной внедряемой командой на запуск. Схема зафиксирована [в описании длительных операций](07-playbook.md#14-запустить-длительную-операцию). |
| `ICommandInjectable`, `CommandInjectableCommand` | Позволяют заменить исполняемую команду. При отмене запуска в оболочку внедряется пустая команда. |
| `SendCommand` | Передаёт команду в `ICommandReceiver.Receive`. Используется для первой и следующих постановок длительной операции в очередь. |
| `StartCommand`, `StopCommand` | Управляют запуском и останавливают его через общий экземпляр состояния операции. |
| `ICommandReceiver`, `CommandReceiver`, `SendCommand` | Ставят команду на последующее выполнение. Для игровой очереди приёмник оборачивает `Game.Post`. |
| `CommandInjectableCommand`, `RepeatOperationCommand`, `EmptyCommand` | Обёртка делегирует выполнение повторяемому шагу. При остановке выполняет пустую команду. |

## Часть B. Серверный стек

### 3.10 Игра

- `Game(id, IGameQueue, IGameScope, IQuantum)`: `Post`, `HasCommands`, `Pending` (команды в очереди), `Execute()`.
- `TimeQuantum(TimeSpan, TimeProvider)`: `duration < 0` → `ArgumentOutOfRangeException`; `Start()` запоминает момент; `IsOver` = прошло `≥ duration`. В тестах время подменяется `ManualTimeProvider`.
- `Games.Create(id)`: свой `IGameWorld`, свой IoC-скоуп, своя `Storages.GameItem`.
- `GameRunner`, `PostToGameCommand` — см. [02-architecture.md](02-architecture.md) §6.
- Тесты: `GameTests`, `GameRegistrationTests`, `TimeQuantumTests`, `GameRunnerTests`, `GameRunnerRegistrationTests`.

### 3.11 Серверный поток и очереди

- `ICommandQueue`: `Add`, `AddFirst`, `TryAdd` (с учётом ёмкости), `Take` (блокирует), `TryTake`, `CompleteAdding`, `Count`; после `CompleteAdding` добавление → `InvalidOperationException`.
- `BlockingCommandQueue` — простая FIFO; `PriorityCommandQueue` — по приоритету (`IPrioritizedCommand.Priority`, больше — раньше), внутри приоритета FIFO; `AddFirst` обгоняет всех.
- `QueueScheduler` — FIFO запланированных игр (не потокобезопасен).
- `ServerThread` управляет запуском, очередью и остановкой потока. `IServerThreadLoop` отвечает за выполнение очередного шага и опустошение очереди. Приёмник команд в цикле передаёт ошибки в `IExceptionHandler`. `HardStopCommand` и `SoftStopCommand` проверяют, что выполняются потоком, которому предназначены.
- Ёмкость ящика — `ServerOptions.Queues.InboxCapacity`. Когда поток не может принять сообщение, а также когда игра сейчас не в состоянии `Running` или буфер переноса полон, бросается `ServerOverloadedException` (HTTP 503 с `Retry-After: 1`).
- Тесты: `ServerThreadTests`, `ServerThreadRegistrationTests`, `CommandCollectionsTests`, `PriorityQueueTests`.

### 3.12 Маршрутизация

- `IHashFunction.Hash(string) → ulong`; `FnvHashFunction` (по умолчанию), `Sha256HashFunction`.
- `ConsistentHashRing<TNode>(hash, replicas)`: `Add(id, node)` (дубль → `ArgumentException`), `Remove(id) → bool`, `Find(key)`, `Count`.
- `BoundedLoadRouter<TNode>(ring, meter, tolerance, probes)`; `tolerance ≥ 0`, `probes ≥ 1`. `PlacementLoadMeter`, `PlannedMoves`, `PlanningRouter` учитывают игры, которые прямо сейчас переезжают.
- Регистрация: `RegisterIoCDependencyRouting(replicas[, hash])` → `Routing.Ring`, `Routing.Thread(gameId)`; `RegisterIoCDependencyBoundedLoadRouting(tolerance, probes)` подменяет `Routing.Thread` и маршрут ребаланса.
- Тесты: `ConsistentHashRingTests`, `FnvHashFunctionTests`, `Sha256HashFunctionTests`, `RoutingRegistrationTests`, `BoundedLoadRouterTests`, `BoundedLoadRoutingRegistrationTests`, `PlacementLoadMeterTests`, `PlannedMovesTests`.

### 3.13 Сообщения

- `JsonMessageParser.Parse(text)` → `IMessage{GameId, Command, Args}`. Не JSON, не объект, нет строки `gameId`/`command` → `MessageFormatException`.
- `MessageReceiver.Receive(text)`: разбор → поиск игры → `Send`. Неизвестная игра → `KeyNotFoundException("The game "X" is not running on this server.")`.
- `GameRegistry` — `ConcurrentDictionary`; дубль `gameId` → `ArgumentException`.
- `IoCMessageInterpreter` резолвит `Messages.Command.<command>`. Из коробки есть только `CreateItem`; остальные регистрирует приложение.
- Тесты: `JsonMessageParserTests`, `MessageReceiverTests`, `GameRegistryTests`, `MessagesRegistrationTests`, `CommandWhitelistTests`, `MessageDecoratorRegistrationTests`.

### 3.14 Сервер

- `Server` + состояния (`Servers/States/*`) — описаны в [02-architecture.md](02-architecture.md) §9.
- `IServer = IServerLifecycle + IServerThreads + IServerAvailability`.
- Регистрация: `RegisterIoCDependencyServer(threadCount)` → `Server.Instance` и команды `Server.Start`, `Server.SoftStop`, `Server.HardStop` (`Resolve<Platform.Runtime.ICommand>(key).Execute()`). Команды: `StartServerCommand`, `SoftStopServerCommand`, `HardStopServerCommand`.
- Потребители проверяют состояние через `IsRunning` / `EnsureRunning()`.
- Тесты: `ServerTests`, `ServerRegistrationTests`.

### 3.15 Предметы и снимки

| Файл | Роль |
|---|---|
| `Items/ItemCreator.cs` | `Create(kind, id, props)`; `Id`/`Kind` в `props` запрещены |
| `Items/CreateItemCommand.cs`, `CreateItemMessageCommand.cs` | создание предмета из сообщения `CreateItem` |
| `Serialization/JsonValueCodec.cs` | значения с тегами типов |
| `Serialization/ItemSerializer.cs`, `IoCItemSchema.cs` | предмет ↔ JSON по схеме вида |
| `Serialization/CommandJsonSerializer.cs`, `MessageCommandSerializer.cs` | команды очереди ↔ JSON |
| `Serialization/SnapshotGameCommand.cs`, `RestoreItemsCommand.cs` | снимок и восстановление |

Сообщение `CreateItem`: `{"gameId":"g","command":"CreateItem","args":{"kind":"Ship","id":"s1","properties":{"Fuel":{"type":"int","value":10},"Owner":{"type":"string","value":"p1"}}}}`. Нет `kind` или `id` → `MessageFormatException`.

Тесты: `GameSnapshotTests`, `GameItemCreationTests`, `FileSnapshotStoreTests`.

Регистрации: `RegisterIoCDependencyGameSnapshot` (кодек, типы значений, `Games.Snapshot`, `Games.Restore`), `RegisterIoCDependencyGameItems` (`Items.Create`, `Messages.Command.CreateItem`), `RegisterIoCDependencyItemKind(kind, свойства)`, `RegisterIoCDependencyValueType<T>(тег, write, read)`.

### 3.16 Управляемые игры, перенос, ребаланс, удаление потока

| Класс | Роль |
|---|---|
| `GameRuntime` | фасад: `Start(id)`, `Find`, `Games`, `SnapshotAndStop(store)`, `Restore(store)`, `AddThread`, `Rebalance`, `RemoveThread(id)`, `Transfer(id, destination)`, `Receive(snapshot)`, `Send(message)` |
| `ManagedGameRegistry`, `ManagedGameHost` | реестр игр и хост игры (`State`, `Thread`, `BeginTransfer`, `CommitTransfer`, `CancelTransfer`, `Relocate`) |
| `GameHostLifecycle`, `GameHostTransferService` | состояние и буфер сообщений во время переезда |
| `GameLifecycle` | запуск и восстановление игр |
| `GameSnapshotService` | снимок и восстановление всех игр, `FileSnapshotStore` |
| `GameTransferService` | перенос на другой сервер, `IRemoteServer` |
| `GameRebalanceService` | добавление потока и перераспределение |
| `ThreadRemovalService` | эвакуация игр и удаление потока |

Одновременно допускается одна операция над топологией (замок `lifecycle`); перенос и приём при занятом замке отвечают `ServerOverloadedException`.
Тесты: `GameTransferTests`, `GameTransferFailureTests`, `ThreadRebalanceTests`, `ThreadRemovalTests`, `ServerSnapshotTests`, `ManagedGameValidationTests`, `RuntimeAbstractionTests`, `HostCompositionCoverageTests`, `ServerHostTests`.

### 3.17 Обработка ошибок

- `ErrorAction { Retry, Skip, StopGame, StopThread }`.
- `ExceptionErrorPolicy(rules)`: `Decide(error, attempt)`; правило по точному типу исключения, затем по базовому, иначе `Skip`; `Retry` после исчерпания попыток превращается в `Skip`.
- `ErrorPolicyCommand(action, recovery)`: выполняет действие и при исключении делегирует `IErrorRecovery`. Реализации действий: `RetryErrorAction`, `SkipErrorAction`, `StopGameErrorAction`, `StopThreadErrorAction`, `StopCurrentThreadErrorAction`.
- `ILog` (`MemoryLog`, `LoggingExceptionHandler`, в HTTP — `ApplicationLog`): записывает игру, исключение, решение и номер попытки.
- Ключи: `Errors.Policy`, `Errors.Log`, `Messages.Decorate` (подключение к конвейеру).
- Политика применяется только к командам-сообщениям. Тесты: `ErrorPolicyTests`, `ErrorRecoveryRegressionTests`, `ThreadErrorRecoveryTests`.

### 3.18 HTTP (`SpaceBattle.Http`)

| Эндпоинт | Запрос | Ответы |
|---|---|---|
| `POST /auth/player-token` | JSON `{login, password, game}` | `200` токен и срок действия, `400` неверная форма запроса, `401` неверные учётные данные, `403` недоступная партия |
| `POST /messages` | заголовок `Authorization: Bearer <JWT>`; тело — JSON-сообщение `{gameId, command, args}` | `202` принято; `401` нет или неверен токен; `403` токен другой игры / нет права; `400` неверный формат, JSON или команда не из белого списка; `404` игра не найдена; `503` + `Retry-After: 1` сервер перегружен |
| `POST /games/{id}/transfer` | то же + тело `{"destination": "<имя сервера>"}`; токен должен быть для игры `{id}` и содержать право `transfer` | `204` готово; `401`; `403`; `400`; `404` неизвестный получатель; `502` ошибка связи с получателем; `503` занят |
| `GET /operations/transfers` | Bearer-токен оператора из `ServerTransfer:OperatorToken` | `200` со списками `games` и `destinations` |
| `POST /operations/transfers` | тот же токен и тело `{"gameId":"demo","destination":"server-b"}` | `204` перенос подтверждён; `404` партия или получатель отсутствуют; `409` конфликт; `502` ошибка связи; `503` занят |

Имена серверов-получателей приложение задаёт словарём `IReadOnlyDictionary<string, IRemoteServer>` (в `HostComposition` по умолчанию пуст: переносить некуда, пока он не заполнен).

Пакет `PeerTransferHost` заполняет словарь из `ServerTransfer:Peers`. При отключении пакета маршруты игрока, оператора и межсерверного протокола отсутствуют. `PeerTransferEndpoints` принимает запросы адаптера на `/internal/game-transfers`. Подготовка возвращает `201`. Подтверждение активированной партии возвращает `204` даже при повторе. `410` означает подтверждённую отмену, а `404` означает неизвестный идентификатор. Каждый запрос требует межсерверный `ServerTransfer:SharedKey`. Исходный запрос `POST /games/{id}/transfer` авторизуется JWT игрока с правом `transfer`.

Маршруты `/operations/transfers` используют отдельный секрет оператора длиной от 32 символов. При пустом или коротком секрете маршруты возвращают `404`, при неверном токене — `401`. Удалённые запросы требуют HTTPS. Каталог выдаёт только ID работающих партий и имена получателей. Перенос вызывает штатную операцию `HttpGameServices.Transfer`.

Поле `targets` в ответе каталога уточняет тип адреса. Каждый получатель представлен объектом `{ "name": "...", "isLoopback": true }`. Значение `false` означает сетевой адрес, `null` — транспорт без адреса в штатной конфигурации. Поле `destinations` содержит имена всех получателей.
Настройки сервера — секция `Server` в `appsettings.json` (см. [07-playbook.md](07-playbook.md) §1).
Тесты: `HttpApiTests`, `HttpTransferFailureTests`, `ServerLifetimeAbstractionTests` (на базе `Microsoft.AspNetCore.Mvc.Testing`); сквозной тест жизненного цикла — в ветке `test/server-e2e`.

### 3.19 Права игрока (`Authentication/*`)

| Класс | Роль |
|---|---|
| `JwtPlayerTokenValidator` | проверка подписи, срока, издателя, аудитории; результат `PlayerIdentity` |
| `PlayerTokenService` | проверка личности через `IPlayerCredentialVerifier`, доступа к партии через `IPlayerGameAccess` и вызов `IPlayerTokenIssuer` |
| `JwtPlayerTokenIssuer` | подпись игрового JWT с фиксированным сроком, идентификатором игрока и идентификатором партии |
| `AuthenticatedMessageReceiver` | разбор, сверка игры токена, белый список, отправка |
| `PlayerAuthorizationInterpreter`, `PlayerAuthorizationCommand` | проверка прав перед выполнением команды |
| `PlayerCommandPermissions`, `PlayerItemPermissions` | какие команды и предметы доступны игроку |
| `TargetItemResolver` | достаёт идентификатор предмета из `args` по `CommandTargets` |
| `ExistingItemOwnerRule`, `NewItemOwnerRule` | правила `existing-owner` и `new-owner` |
| `ScopedItemOwners` | определяет владельца предмета по хранилищу игры |
| `OwnerClaim` | читает `args.properties.Owner` (тип `string`) из сообщения `CreateItem` |

Ошибки: `UnauthorizedAccessException` (HTTP 403) для всех отказов. Тесты: `AuthenticationTests`, `PlayerAuthorizationTests`, `AccessRuleConfigurationTests`.

### 3.20 Правила партии и подстановка команд

`IFleetRoster` предоставляет согласованный список участников при старте. `FleetOrderCommand` получает идентификатор игрока из аутентифицированного сообщения и передаёт запрос в `IFleetOrderActionFactory`. Для одного предмета используется прежняя `IAuthorizedActionFactory`. Для контекстного действия `FleetContextOrder` описывает роль основного предмета и остальные роли. Адаптер `IObjectAccessAreas` определяет области по `Owner` для существующего `InheritedGrantRule`. Снимок содержит список участников. При восстановлении области и права строятся заново.

Параметры адресуются публичным именам. `objects.<вид>` относится к предметам с данным `Kind`, а `commands.<шаг>` — к фабрике шага с данным именем. Сопоставление учитывает регистр. Имена и JSON согласуются в лобби и восстанавливаются из снимка.

Серверная схема `Config/ObjectRules.json` перечисляет доступные поля объектов. Каждое поле задаёт интерфейс адаптера, читаемое свойство и имя преобразователя. Одна запись схемы применима к любому виду, который использует этот интерфейс. При старте и восстановлении свойства связываются со значениями по `Kind` в скоупе партии. Для поля без согласованного значения адаптер использует базовую стратегию. Проверка схемы сопоставляет тип свойства с типом, который возвращает преобразователь.

Преобразователь `IGameObjectRuleValue` разбирает JSON и возвращает функцию чтения свойства. Для постоянного значения используйте `GameObjectRuleValue<T>.Constant`. Встроены `integer` для `int`, `angleSteps` для `Angle` и `speed` для вычисляемого вектора по текущему направлению объекта. Новый преобразователь можно зарегистрировать через DI и указать его имя в схеме.

Фабрика настраиваемого шага реализует `IConfiguredRuleCommandFactory<TTarget, TSettings>`. Регистрация задаёт декодер, значение по умолчанию и адаптер входного объекта. Декодер вызывается при проверке известного параметра и при сборке команды. Он проверяет форму и допустимые значения без побочных эффектов.

`GameClassParameter<TSettings>` связывает значение из `parameters` с контрактом настроек класса. Например, `ProjectileSettingsRule` передаёт два числа через уже существующий интерфейс `IShooting`. Любой другой модуль может зарегистрировать свою привязку в DI. Критерий подстановки для обработчика параметров: проверка предложения не меняет игру; корректное значение устанавливается в скоупе соответствующей партии, а после восстановления даёт те же настройки. Для команды действуют также предусловия, эффекты и ошибки контракта конкретной операции.

Параметры партии хранятся как именованные JSON-значения. Реализации `IGameRuleParameter` проверяют значение в `Validate` перед публикацией предложения и подключают поведение в игровом скоупе через `Install`. HTTP-хост получает обработчики из DI. Встроенный `ShipSpeedRule` задаёт скорость для адаптера `IMoving` корабля. Данные неизвестного параметра сохраняются в предложении и снимке. Для игрового эффекта требуется обработчик с соответствующим именем.

HTTP-обработчики пакета `GameLobbyHost` получают `IGameRuleRooms`. [Регистрация проверок состава и стратегии голосования](architecture/04-rules.md). Через `IGameRulesLobby` участник читает предложение, предлагает другую версию и подтверждает выбранную. Для запуска `AgreedGameStarter` использует отдельный контракт `IConfirmedGameStart`. Его реализация проверяет версию и подтверждения до вызова фабрики и возвращает ту же игру при повторном старте.

Расширение реализует `IRuleCommandFactory<TTarget>.Create(TTarget)` и возвращает `Platform.Runtime.ICommand`. Например, фабрика перемещения принимает `IMoving`. Код регистрации связывает имя шага с фабрикой и адаптером из `IGameItem` в `IMoving`. Для операции над участниками в нескольких ролях входом может служить `ICommandContext`. Фабрика создаёт команду без изменения игрового состояния. Изменения происходят при вызове `Execute()`.

`GameActionRules` хранит копию предложенных последовательностей. `GameRulesLobby` учитывает участников, версии и подтверждения. `AgreedGameStarter` запускает согласованную партию через фабрику игры и контракт жизненного цикла. IoC-регистрации связывают шаги с реализациями в скоупе партии.

`StartingFleetPlugin` связывает правило `Fleet.Starting` со встроенными шаблонами и планировщиком. Планировщик проверяет состав и готовит объекты для инициализатора партии. Для партии с этим правилом `CreateItem` от игрока отклоняется при выполнении через конвейер команд. Начальный состав создаётся только в фазе старта. [Пример согласованных правил](07-playbook.md#стартовые-флотилии-из-шаблонов).

Контракт относится к конкретной операции. Например, обе реализации шага перемещения должны принимать те же допустимые объекты, при каждом выполнении читать текущую скорость, прибавлять её к позиции и сохранять топливо. При отсутствии скорости обе сигнализируют `KeyNotFoundException` и сохраняют прежнюю позицию. Общий контрактный тест `RuleCommandContractTests` проверяет штатную и подменную реализации через один вызов `Commands.Action`. Для шага с другими эффектами выбирают собственное имя и определяют его контракт. Порядок шагов и HTTP-пример описаны в [рецепте согласования партии](07-playbook.md#11-согласовать-правила-партии).

### Геометрия игровой партии

Типы Vector, Angle, IMoving, IRotating, MovementSegment, WorldCollisionFrame, TrackMovementWriteCommand и ключи движения и столкновений поставляет Geometry.GameValues. Пространство имён SpaceBattle.Lib сохранено. Прежние потребители этих типов должны добавить ссылку на Plugins/Geometry.GameValues/Geometry.GameValues.csproj и пересобраться. Состав физического тика и таблицы остаются в пакетах движения и CollisionPlugin.

При первом обращении общий каталог GameValueModules находит открытые реализации IGameValueModule из *.GameValues.dll в доверенной директории приложения. Пакет определяет представления для адаптеров, преобразователи полей правил и регистрацию кодеков на каждом сервере. Сборка общая для загружаемых игровых пакетов, поэтому в состав боевой поставки положите Geometry.GameValues.dll рядом с хостом. Не давайте игрокам права записи в каталог приложения. Для счётчика и шахмат можно исключить эту DLL, CollisionPlugin, таблицы и генератор.

Геометрия сохраняет целочисленные координаты vector, угол angle в восьмых долях оборота и округление скорости от нуля при равном расстоянии. Старые документы читаются с тем же пакетом. Восстановление проверяет теги свойств до создания партии. При отсутствии кодека верните пакет в поставку и перезапустите процесс.

## Адаптер токенов

В Plugins/JwtPlayerAdapter находятся JwtPlayerTokenIssuer, JwtPlayerTokenValidator и JwtValidatorFactory. Прежнее пространство имён SpaceBattle.Lib сохранено. Библиотека сервера предоставляет IPlayerTokenValidator, IPlayerTokenValidatorFactory и независимую от формата токена привязку сообщения к игроку. Дерево прав остаётся в Authorization.


### Формат хранилища снимков

GameSnapshotService координирует паузу, сохранение и остановку партии. Выбор формата отдельной партии остаётся за IGameSnapshotFormatWriter и IGameInputFacade. Версии разделов модулей описаны в [справочнике IoC](04-ioc-keys.md#версионные-разделы-снимка).

FileSnapshotStore принимает третьим аргументом ISnapshotSetFormat для кодирования всего словаря документов. Два аргумента сохраняют прежний JSON через JsonSnapshotSetFormat. Передайте настроенное хранилище в ServerComposition.Create через snapshots или зарегистрируйте ISnapshotStore в модуле хоста. При замене формата нужен читатель предыдущего файла или перенос данных до запуска. Ошибка кодирования не заменяет прошлую версию файла. MemorySnapshotStore хранит отдельные документы без дополнительной сериализации словаря.


## Граница между механиками и SpaceBattle.Lib

Все десять ранее привилегированных пакетов собираются без доступа к внутренним типам библиотеки. Для DamagePlugin и RefuelPlugin используется `ContextCommandRegistration.ForPair`, для StartingFleetPlugin — `IGameInputFacade` с расширением `ReadDocumentFile`. RotationPlugin и SingleStepPathsPlugin изначально обходились публичными типами. При обновлении разверните пересобранные пакеты вместе с библиотекой. Старые DLL, обращавшиеся к внутренним типам, несовместимы с новой границей доступа. Ключи команд, формат данных и маршруты остаются прежними.

BattleRulesPlugin управляет часами через адаптер `BattleClockLifecycle` контракта `IGameMechanicLifecycle`. При каждой активации он заново проверяет состояние боя и режим времени. Во время паузы прошедшее время не растёт. BattleLimitsPlugin читает параметр из текущей области игры через `ReadParameter` и `IGameParameterReader<T>`. Значение по умолчанию вычисляется только при отсутствии параметра. Ошибка чтения передаётся вызывающему коду.

MovementPlugin и ShootingPlugin используют именованные параметры прежних документов через защищённый конструктор `GameObjectRuleParameter<T>`. Явные параметры вида имеют приоритет над прежними значениями. Для чтения без установки свойств используется `IGameParameterReader<T>`. Проверка расхода топлива находится в MovementPlugin.

## Длительные действия и откат вставок

В штатном пути движения команды получают журнал из `IGamePluginServices.Undo`. Для прежней регистрации парных команд `ScopedOperationCommands.Create` создаёт команды запуска и остановки. Пара может храниться у объекта между действиями. Журнал разрешается при выполнении каждой команды в текущей области IoC. При выполнении вне транзакции обработчику передаётся null.

Хранилище с собственным откатом вставок может реализовать `IInsertionJournal`. Метод `RecordsInsertionsFor` возвращает true, только если вставки регистрируются в переданном журнале. В этом случае декоратор `ProjectileInsertionEffect` возвращает исходную команду. Если хранилище не подтверждает участие в этой транзакции, декоратор сохраняет компенсацию, которая сравнивает набор объектов до и после исполнения, в том числе при исключении. При обновлении разверните пересобранные MovementPlugin и ShootingPlugin вместе с библиотекой.

## Время жизни сервисов и границы сборок

Для нового сервиса выберите ключ в пространстве `Plugins.`. Метод `GamePluginService<T>.Declare` сохраняет результат фабрики для одной игры. Метод `DeclareTransient` вызывает фабрику при каждом разрешении. Оба варианта регистрируются через `RegisterService` и проверяются на конфликт ключей.

Для совместимости `LegacyServiceExports` сохраняет четыре старых имени. Сервисы `Battle.Progress`, `World.State.ShipClassifier` и `World.State.ProjectileCollisionDetector` создаются при каждом запросе. Сервис `World.State.ProjectileLifecycle` хранит состояние в пределах партии. Новые имена в список добавлять не требуется. До переноса этих соответствий в слой совместимости ядро ещё знает четыре имени конкретной игры.

`RuntimeBoundaryTests` проверяет отсутствие разрешений `InternalsVisibleTo` у SpaceBattle.Lib. Отдельные разрешения в BattleContracts не дают доступа к внутренним типам ядра.

## Модуль приказов флотилии

Пакет `FleetOrdersHost.dll` подключается под именем `FleetOrders`. Он входит в штатный набор без выбранного профиля и в профили `demo` и `full`. Профили `portable` и `minimal` его не выбирают. В публикацию с `PortableGames=true` сборка не включается. При собственном именованном профиле SpaceBattle добавьте `"FleetOrders": {}` в его `Modules`. При автоматическом обнаружении пакетов модуль можно отключить настройкой `Server:Modules:FleetOrders=false`.

Хост регистрирует `IGameOrderModule` и стандартную стратегию `IProgramOrderMapper`. При настройке сервера `RegisterIoCDependencyFleetOrders.Execute` устанавливает интерпретатор с политикой отказа. Когда партия получает план, `PluginActionsStep` собирает действия и ограничивает их согласованным набором. Затем `Bind` модуля флота настраивает роли из пакетов и дерево доступа для участников в области этой партии. Проверка разрешений относится ко всем объектам приказа. При отсутствии модуля общая сборка действий не устанавливает эти обработчики.

Отдельный профиль позволяет исключить регистрацию флота. В переносимую поставку не входят FleetContracts и FleetOrdersHost. Для примера игры без флота см. [руководство](07-playbook.md#приказы-программ-для-другой-игры).

## Игровой мир и права

| Сборка | Ответственность |
| --- | --- |
| SpaceBattle.Lib | Интерфейсы мира, участники, описание ролей действия, общие политики доступа и дерево областей |
| FleetContracts | Имена разрешений, FleetOrderCommand, IFleetOrderActionFactory и совместимые описания ролей |
| FleetOrdersHost | Сопоставление владельцев с областями, выдача прав, проверка ролей и исполнение приказа |
| StartingFleetPlugin | Планирование состава, проверка значений и создание стартовых объектов |

При согласовании партии модуль флота создаёт область для каждого участника. В неё попадают объекты с соответствующим свойством Owner. Доступ на чтение и выполнение согласованных действий выдаётся внутри этой области. Доступ к дополнительным ролям проверяется до исполнения команды. Общая библиотека не ссылается на сборки флота. В ней осталась строка `FleetOrder` для совместимости старых конструкторов отправителя без явно заданной стратегии.

При обновлении разверните FleetContracts.dll рядом с FleetOrdersHost.dll в полной поставке. Пересоберите плагины, которые используют вынесенные типы, свойство GamePluginAction.ContextOrder или интерфейсы лобби. Пространство имён SpaceBattle.Lib сохранено. Ранее собранная DLL может ссылаться на старую сборку. Формат JSON снимков и имена секций не менялись.

## Валидация токена и выдача токена

Профили demo, full, minimal и portable подключают JwtValidation. Для собственных именованных профилей добавьте `"JwtValidation": {}` в Modules или подключите другой валидатор. Пакет PlayerTokens независимо управляет маршрутом выдачи JWT. Выключение выдачи оставляет проверку входящих запросов включённой.

При создании сервера заданный расширением `UseTokenValidator` имеет приоритет. Если такого расширения нет, HTTP-хост требует единственную `IPlayerTokenValidatorFactory`. Её метод Create вызывается после применения настроек сервера. Отсутствие фабрики или несколько фабрик останавливают запуск. Прямые вызовы прежних перегрузок ServerComposition.Create вне HTTP сохраняют прежнюю совместимость с JWT.

Для поставки без JWT задайте `-p:JwtAuthentication=false` при публикации HTTP-проекта и выберите профиль без JwtValidation и PlayerTokens. Подключите свой IHttpHostModule с проверкой токена. Пример SessionProbe предназначен только для изолированной проверки одной тестовой партии и не входит в поставку.

## Выбор поведения и проверка ветвей

- В `OrderFailureClassification` сначала срабатывают классификаторы расширений, затем стандартные правила для типов исключений с учётом наследования. Первый непустой результат завершает цепочку. Для неизвестной ошибки остаётся `execution_failed`.
- `JsonGameInputReader` выбирает преобразователь по `JsonValueKind`. `GameInputFacade` отдельно нормализует версию схемы. Список шагов под именем `schemaVersion` остаётся допустимым действием старого формата.
- Для нового профиля нагрузки добавьте функцию в `LoadProfiles`, для нового сценария — фабрику в `LoadWorkloads`. Валидация и запуск используют одни и те же имена с учётом регистра. `LoadScenario.Validate` собирает все ошибки полей за один вызов.
- `DashboardRuntimeState` определяет состояние потока по завершению задачи и признаку остановки. `PlayerTokenEndpoints` выбирает HTTP-ответ по типу результата, а `PeerTransferConnection` создаёт исключение по коду ответа узла.
- Параметры запуска игры и исполнителя проверяются на границе регистрации IoC. Фабрика исполнителя принимает необязательную функцию допуска. Ожидающая команда начинает исполняться после открытия допуска.
