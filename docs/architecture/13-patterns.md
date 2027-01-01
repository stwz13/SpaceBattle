# 13. Архитектурные паттерны и SOLID

Паттерны рассматриваются через существующие контракты и применение в коде. При проектировании расширения полезно определить, какое поведение меняется, где находится точка подключения и какой тест проверяет сохранение контракта.

## 13.1. Карта паттернов

| Паттерн | Где применяется | Решаемая задача |
| --- | --- | --- |
| Command | `ICommand`, `MacroCommand`, `INamedOperation`, `IManagementCommand` | Представить действие исполняемым объектом и подключать новые действия |
| Composite | `MacroCommand`, `IModuleGroup` | Собрать составное действие или профиль из частей |
| Factory Method / Factory | `IGameItemFactory`, `IGameRunnerFactory`, фабрики IoC и `ProvideFactory` | Сосредоточить создание объектов и связывание зависимостей |
| Adapter | `GameModuleAdapter`, `GameApplicationModule`, `GameModuleSource`, сгенерированные адаптеры игровых объектов | Согласовать разные контракты и представления |
| Strategy | `IHashFunction`, `IErrorPolicy`, `IAccess`, `ICheckpointCodec`, `IArgumentDecoder` | Независимая замена алгоритма или политики |
| State | `IServerState`, `CreatedServerState`, `RunningServerState`, `ClosedServerState` | Разрешённые действия зависят от текущего состояния сервера |
| Builder | `ProfileBuilder`, `BattleOptionsBuilder` | Поэтапно составить и проверить конфигурацию |
| Facade | `Instance`, `GameInputFacade`, `GameRuntime` | Предоставить клиенту устойчивую границу сложной подсистемы |
| Decorator | `DecorateReceiver`, `DecorateRecovery`, `ErrorPolicyCommand`, `AuthorizedActionCommand` | Добавить проверку или обработку ошибки вокруг исполнения |
| Bridge | `IGameInputFormatReader`, `IArgumentDecoder`, `ICheckpointCodec` | Отделить работу предметного API от представления входа и снимка |
| Memento (снимок состояния) | `SnapshotGameCommand`, `ModuleSnapshots`, `StateSection` | Сохранить состояние для осмысленного восстановления |
| Observer (уведомление) | `ICommittedTickListener`, `IMeasurements`, `IEventSink` | Реакции на завершённый тик, метрики, передача событий |
| Proxy / Router | `RemoteStore`, `IRemoteServer`, `Router` | Обращение к удалённому узлу и маршрутизация по владельцу |
| Object Pool | Пакет `ObjectPoolHost`, стратегии аренды и возврата | Повторно использовать допустимые игровые объекты |

IoC и Dependency Injection являются механизмами композиции и реализации DIP, а не отдельными паттернами GoF. Консистентное хэширование, журнал поручений, очереди и квоты — алгоритмы и архитектурные механизмы. Их применение описано в [главе 2](02-runtime.md) и [главе 12](12-platform.md).

## 13.2. Command и Composite

Игровые действия реализуют [Platform.Runtime.ICommand](../../Server/Platform.Runtime/Interfaces/ICommand.cs) с методом `void Execute()`. Команда получает через конструктор данные операции, адаптеры и зависимости. Фабрика в регистрационном слое связывает их с игровым скоупом. Поэтому очередь может одинаково исполнять перемещение, запись свойства, остановку потока и составное действие.

Команда перемещения в пакете MovementPlugin получает интерфейс возможностей `IMoving`, изменяет позицию на значение вектора `Velocity`. Конкретный игровой объект и способ его хранения скрыты адаптером. Пакет объявляет типы команд и регистрирует их через `RegisterGeneratedCommands`.

[MovementPlugin.cs](../../SpaceBattle/Plugins/MovementPlugin/MovementPlugin.cs) · [MoveCommand.cs](../../SpaceBattle/Plugins/MovementPlugin/MoveCommand.cs) · [IMoving.cs](../../SpaceBattle/Plugins/Geometry.GameValues/Interfaces/IMoving.cs).

[MacroCommand](../../SpaceBattle/SpaceBattle.Lib/Commands/MacroCommand.cs) сам реализует `ICommand`, а при выполнении последовательно вызывает вложенные команды. [ActionCompositionStrategy](../../SpaceBattle/SpaceBattle.Lib/Strategies/ActionCompositionStrategy.cs) читает конфигурацию действия, разрешает зарегистрированные шаги и собирает макрокоманду. Пример штатного перемещения — проверка топлива, движение, списание топлива. Состав конкретной партии может определяться опубликованным действием и согласованными правилами.

~~~mermaid
classDiagram
    class ICommand {
        <<interface>>
        +Execute()
    }
    class MacroCommand {
        -ICommand[] commands
        +Execute()
    }
    class ConcreteCommand {
        +Execute()
    }
    ICommand <|.. MacroCommand
    ICommand <|.. ConcreteCommand
    MacroCommand o-- "0..*" ICommand
~~~

В универсальном исполнении самостоятельная операция объявляет имя, тип входа, проверку доступа и действие. Регистрация нескольких `INamedOperation` позволяет дополнить приложение без изменения его словаря вручную. Консольные действия обслуживания реализуют `IManagementCommand` и также выбираются по имени.

[NamedOperation.cs](../../Server/Platform.Contracts/NamedOperation.cs) · [команды Ledger](../../Server/PluginFixtures/LedgerFixture) · [команды Tickets](../../Server/PluginFixtures/TicketsFixture) · [ManagementCommands.cs](../../Server/Adapters.Console/Requests/ManagementCommands.cs).

**Что проверять:** последовательность шагов, отказ на промежуточном шаге, изменение только разрешённого состояния, отсутствие двойного исполнения при повторе поручения. Для атомарности требуется соответствующая транзакционная стратегия. Сам по себе простой `MacroCommand` только последовательно исполняет шаги.

## 13.3. Factory и Dependency Injection

Создание объектов отделено от использующего их поведения. Например, `GameItemFactory` создаёт игровой предмет, а `DefinedGameItemFactory` учитывает описание вида, начальные свойства и правила. `GameRunnerFactory` связывает игровую партию с планированием. Фабрики выбираются в регистрациях.

[GameItemFactory.cs](../../SpaceBattle/SpaceBattle.Lib/Factories/GameItemFactory.cs) · [DefinedGameItemFactory.cs](../../SpaceBattle/SpaceBattle.Lib/Factories/DefinedGameItemFactory.cs) · [GameRunnerFactory.cs](../../SpaceBattle/SpaceBattle.Lib/Factories/GameRunnerFactory.cs).

В игровом ядре зависимости разрешаются по ключам App.Ioc. Регистрационные команды `RegisterIoCDependency…` устанавливают стратегии, которые получают нужные сервисы и создают команды. Команда предметной области принимает уже подготовленные зависимости. В `SpaceBattle.Lib/Commands`, `Receivers`, `Processors` и других предметных папках прямое обращение к `Ioc` запрещено архитектурными ограничениями.

В универсальном профиле `Provide<T,TImplementation>` связывает контракты и классы, а `ConstructorActivator` создаёт объект по проверенному плану. `ProvideFactory` предназначен для фабрик без зависимостей профиля. Область жизни явно управляет созданным экземпляром.

[Registration.cs](../../Server/Platform.Runtime/Registration.cs) · [ActivationPlan.cs](../../Server/Platform.Runtime/ActivationPlan.cs) · [BattleComposition.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/BattleComposition.cs).

**Что проверять:** фабрика создаёт объект с правильными инвариантами в правильной области жизни. Два экземпляра игры имеют раздельное изменяемое состояние. Ошибка активации освобождает уже созданные ресурсы. Подстановку реализации можно провести через регистрацию, сохранив прежние контракты потребителя.

## 13.4. Adapter

Объект игры хранится через `IGameItem` как набор свойств. Предметной команде требуется узкая возможность, например `IMoving` или `IRotating`. Генератор [AdapterSourceBuilder](../../SpaceBattle/SpaceBattle.Lib/Builders/AdapterSourceBuilder.cs) строит реализацию такого интерфейса. Свойства адаптера связываются с зарегистрированными стратегиями чтения и записи объекта. Код компилируется Roslyn, и фабрика команды получает реализацию нужной возможности.

~~~mermaid
flowchart LR
    command["MoveCommand"] --> contract["IMoving"]
    contract --> adapter["Сгенерированный адаптер"]
    adapter --> item["IGameItem"]
    adapter --> strategies["Стратегии чтения / записи"]
~~~

Адаптеры применяются и на границе модулей. `GameModuleAdapter` переводит декларации `IGameModule` в `IGamePluginRegistration`. `JsonModuleAdapter` принимает типизированный модуль `IDataGameModule`. `GameApplicationModule` подключает прежние игровые экспорты к `ProfileBuilder` через общий `IApplicationModule`. `GameModuleSource<TModule>` предоставляет эту же адаптацию для нового прямого модуля профиля.

[GameModuleAdapter.cs](../../SpaceBattle/SpaceBattle.GameIntegration/GameModuleAdapter.cs) · [GameApplicationModule.cs](../../SpaceBattle/SpaceBattle.GameIntegration/GameApplicationModule.cs) · [GameExportCatalog.cs](../../SpaceBattle/SpaceBattle.GameIntegration/GameExportCatalog.cs) · [GameModuleSource.cs](../../SpaceBattle/SpaceBattle.GameIntegration/GameModuleSource.cs).

На границе транспорта `HttpBridge` связывает формат HTTP, аутентифицированного субъекта и `IEndpoint`. Предметная операция получает `CallContext`, аргументы и состояние. Такое распределение устраняет зависимость приложения от транспорта.

[HttpBridge.cs](../../Server/Adapters.Http/HttpBridge.cs).

**Что проверять:** адаптер соблюдает поведение исходного контракта для ошибок и граничных значений. Разные представления дают эквивалентный результат. При выборе адаптера по приоритету равнозначные кандидаты отклоняются. Контракты сборок разделяются в контекстах загрузки.

## 13.5. Strategy и Bridge

Стратегия помещает заменяемый алгоритм за интерфейсом. Например, `ConsistentHashRing<TNode>` получает `IHashFunction`; хэш-функцию можно выбрать при создании кольца, сохраняя карту виртуальных узлов.

[ConsistentHashRing.cs](../../Server/Platform.Runtime/Routing/ConsistentHashRing.cs) · [FnvHashFunction.cs](../../Server/Platform.Runtime/Routing/FnvHashFunction.cs) · [Sha256HashFunction.cs](../../Server/Platform.Runtime/Routing/Sha256HashFunction.cs).

В игровом ядре `IErrorPolicy` решает, повторять ли действие, пропустить его или запустить соответствующую реакцию. Конкретные реакции подключаются как `INamedErrorAction`. В универсальной платформе `IAccess`, `ICheckpointCodec`, `IMeasurements` и `IArgumentDecoder` разрешаются независимо. Пакет может предоставлять только нужную возможность, например XML-кодек. Штатный JSON-декодер берётся при отсутствии другого.

| Потребитель | Сменная стратегия |
| --- | --- |
| Серверное кольцо | `IHashFunction` |
| Исполнение игровой команды при ошибке | `IErrorPolicy`, именованные реакции |
| Прикладной доступ к операциям | `IAccess` |
| Чтение аргументов прикладной операции | `IArgumentDecoder` |
| Кодирование прикладного снимка | `ICheckpointCodec` |
| Чтение игровых документов | `IGameInputFormatReader` |

Входной контракт `Request.Arguments` связан с `IArgumentDecoder`, а канонический журнал хранит типизированный вход как JSON. Смена внешнего декодера сохраняет контрольную сумму повторного обращения при эквивалентном значении. `GameInputFacade` отделяет чтение форматов игровых правил и предметов от проверок схемы и построения предметных моделей.

[ExceptionErrorPolicy.cs](../../SpaceBattle/SpaceBattle.Lib/Runtime/ExceptionErrorPolicy.cs) · [Extensions.cs](../../Server/Adapters.Extensions/Extensions.cs) · [IArgumentDecoder.cs](../../Server/Platform.Contracts/IArgumentDecoder.cs) · [ArgumentDecoderTests.cs](../../Server/Platform.Tests/ArgumentDecoderTests.cs) · [GameInputFacade.cs](../../SpaceBattle/SpaceBattle.Lib/Serialization/GameInputFacade.cs).

**Что проверять:** обе стратегии соблюдают один контракт. Ошибка преобразования даёт отказ до изменения состояния. Смена внешнего формата сохраняет возможность чтения существующего журнала.

## 13.6. State

[Server](../../Server/Platform.Runtime/Servers/Server.cs) имеет состояния, представленные отдельными реализациями `IServerState`. Например, в Created доступен старт, в Running — операции работающего сервера, Closed фиксирует завершение. Сервер делегирует состояние и команды жизненного цикла соответствующей реализации, а владение топологией и блокировкой остаётся у сервера.

~~~mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Running : Start
    Running --> Closed : SoftStop / HardStop
~~~

Схема показывает основной жизненный цикл сервера, особенности отказов и повторных вызовов определяются [классами состояний](../../Server/Platform.Runtime/Servers/States). Для каждой партии `GameHostLifecycle` хранит текущую фазу `IHostPhase`. Фаза задаёт переходы и определяет, можно ли исполнять команды, начинать перенос или пересылать сообщения другому серверу. В `Moving` партия ещё принадлежит локальному исполнителю. После локального переноса `Resume()` возвращает партию в `Running`. После подтверждения сетевого переноса `MarkMoved()` переводит исходный хост в `Moved`. Пауза самой игры управляется отдельно через `GameExecutionState`.

При обновлении внешних модулей пересоберите их с новым типом свойства `State`. Для решений используйте возможности фазы, например `State.CanBeginMove` для перебалансировки. Свойство `Name` служит для отображения в мониторинге.

[IHostPhase.cs](../../SpaceBattle/SpaceBattle.Lib/Runtime/IHostPhase.cs) · [ManagedGameHost.cs](../../SpaceBattle/SpaceBattle.Lib/Runtime/ManagedGameHost.cs).

**Что проверять:** повторные действия, запрещённый переход, отказ при остановке и переносе, освобождение ресурсов. Описание гонок между переносом и удалением потока находится в [главе 11](11-concurrency.md).

## 13.7. Builder и Composite для конфигурации

`ProfileBuilder.Add` добавляет модули, а `Build` проверяет итоговый граф и возвращает профиль. В отличие от прямой последовательности создания сервисов, промежуточный результат — декларации и правила их связи. `ModuleGroup` реализует `IModuleGroup`, который одновременно является `IApplicationModule`; группа может вкладывать другие модули и группы.

~~~csharp
var profile = new ProfileBuilder()
    .Add(new ExecutionModule())
    .Add(new TicketsModule())
    .Add(new ModuleGroup("custom-capabilities",
        new AccessModule(), new XmlModule()))
    .Build();

await using var root = await profile.StartAsync();
~~~

Пример использует существующие модули. Их пространства имён — Platform.Runtime, Adapters.Execution, TicketsFixture и Adapters.Extensions. Композиция проходит проверку уникальности ID, версий и зависимостей до запуска профиля. Такой же подход используют `ManagementProfile` для команд оператора и `InstallationPackages` для загрузки произвольного числа DLL.

[ProfileBuilder.cs](../../Server/Platform.Runtime/ProfileBuilder.cs) · [ModuleGroup.cs](../../Server/Platform.Runtime/ModuleGroup.cs) · [ManagementProfile.cs](../../Server/Adapters.Console/Requests/ManagementProfile.cs).

В игровой стороне `BattleOptionsBuilder` строит и сверяет настройки сервера перед созданием runtime. Согласованная конфигурация пакетов игры строится отдельным планом через `GameRulePlan` и валидируется перед публикацией.

[GameRulePlan.cs](../../SpaceBattle/SpaceBattle.Lib/Rules/GameRulePlan.cs) · [GamePluginCompatibility.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/GamePluginCompatibility.cs).

**Что проверять:** отсутствующую зависимость, дублирование поставщика и ключа, циклический граф, неправильное время жизни. Ошибка подготовки должна оставить прежний состав партии доступным.

## 13.8. Facade и обёртки исполнителя

Фасад предоставляет клиенту целостный API подсистемы. Для прикладной платформы [Instance](../../Server/Adapters.Execution/Instance.cs) реализует `IEndpoint` и делегирует вызовы специализированным компонентам.

~~~mermaid
flowchart LR
    client["Клиент / UniversalHost"] --> facade["Instance"]
    facade --> dispatcher["RequestDispatcher"]
    facade --> recovery["JournalRecovery"]
    facade --> lifecycle["InstanceLifecycle"]
    dispatcher --> execution["OperationExecutor"]
    recovery --> execution
    lifecycle --> recovery
    execution --> access["JournalAccess"]
~~~

Игровой `GameRuntime` предоставляет операции управления партиями и координирует отдельные сервисы снимков, балансировки и миграции. HTTP-объекты используют серверные контракты и проекции вместо внутренней очереди и хранения.

[GameRuntime.cs](../../SpaceBattle/SpaceBattle.Lib/Runtime/GameRuntime.cs) · [GameSnapshotService.cs](../../SpaceBattle/SpaceBattle.Lib/Runtime/GameSnapshotService.cs).

Классическая композиция декораторов видна в [BattleExtensionRegistration](../../SpaceBattle/SpaceBattle.Lib/Registration/BattleExtensionRegistration.cs). Методы `DecorateReceiver` и `DecorateRecovery` принимают действующую реализацию интерфейса и возвращают новую. Базовый обработчик собирается последовательно с зарегистрированными обёртками. Пакет квитанций использует этот механизм через [RegisterIoCDependencyOrderReceipts](../../SpaceBattle/SpaceBattle.Lib/Registration/RegisterIoCDependencyOrderReceipts.cs).

Исполнение оборачивается дополнительными гарантиями. [ErrorPolicyCommand](../../SpaceBattle/SpaceBattle.Lib/Runtime/ErrorPolicyCommand.cs) сохраняет контракт `ICommand` и передаёт действие в `IErrorRecovery`. [AuthorizedActionCommand](../../SpaceBattle/SpaceBattle.Lib/Commands/AuthorizedActionCommand.cs) совмещает исполнение действия с проверкой доступа. Транзакционные обёртки и регистрации компенсации обеспечивают восстановление изменённых свойств при отказах там, где включён этот режим.

[Транзакционные действия](../10-transactional-actions.md) · [TransactionalPropertyWrites.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/TransactionalPropertyWrites.cs).

**Что проверять:** порядок проверки прав и эффекта, поведение при отказе после первого изменения, совпадение внешних ответов при подстановке обёртки.

## 13.9. Снимки, наблюдатели, удалённые адаптеры и пул

Снимок сохраняет необходимое состояние партии или приложения. Игровой `SnapshotGameCommand` записывает предметы, очередь и расширения по зарегистрированным схемам. `ModuleSnapshots` сохраняет прикладной журнал и секции приложения с версиями и проверками. Этот подход реализует замысел Memento через сериализуемый контракт состояния. Проверяемые данные позволяют восстановить экземпляр и подтвердить целостность истории.

[SnapshotGameCommand.cs](../../SpaceBattle/SpaceBattle.Lib/Serialization/SnapshotGameCommand.cs) · [ModuleSnapshots.cs](../../Server/Adapters.Execution/ModuleSnapshots.cs).

`ICommittedTickListener` даёт игровым механикам уведомление о завершённом тике. Измерения через `IMeasurements` независимы от результата команды: [ExecutionObserver](../../Server/Adapters.Execution/ExecutionObserver.cs) изолирует исключения наблюдателя. Прикладные события публикуются через `IEventSink` с сохранением статуса доставки в журнале и возможными повторными вызовами.

[GamePluginScope.cs](../../SpaceBattle/SpaceBattle.Lib/Registration/GamePluginScope.cs) · [EventOutbox.cs](../../Server/Adapters.Execution/EventOutbox.cs).

`RemoteStore` реализует интерфейс хранения посредством сетевого обращения к реестру, а `Router` разрешает текущего владельца экземпляра и при конфликте повторяет обращение к сменившемуся владельцу. В игровом сервере реализация `IRemoteServer` обслуживает перенос между узлами. Сетевая ошибка не всегда позволяет заключить, что удалённая операция отсутствует; повтор должен учитывать сохранённое решение о переносе.

[RemoteStore.cs](../../Server/Adapters.Execution/RemoteStore.cs) · [Routing.cs](../../Server/Adapters.Execution/Routing.cs) · [Перенос игровых партий](06-persistence.md).

Пакет ObjectPoolHost уменьшает затраты на повторное создание игровых предметов. Переиспользуемый объект перед повторной выдачей проходит сброс определённого состояния. Отбор видов и стратегия возврата описаны его контрактами и конфигурацией.

[ObjectPoolHost](../../SpaceBattle/Plugins/ObjectPoolHost) · [Пул объектов](../21-object-pool.md).

## 13.10. SOLID на практике

| Принцип | Реализация | Критерий при расширении |
| --- | --- | --- |
| SRP | `Instance` отделяет диспетчеризацию, выполнение, восстановление и жизненный цикл. Команда Ledger выражает одно прикладное правило | Изменение одной операции локализуется в её реализации и регистрации |
| OCP | Новые `INamedOperation`, `IManagementCommand`, `IGamePluginSource`, игровые команды, правила и хост-модули подключаются через существующие точки расширения | Вторая реализация добавляется посредством модуля или стратегии |
| LSP | Разные реализации `IEndpoint`, `ICheckpointCodec`, `IRemoteServer` и адаптеры имеют общий контракт | Подстановка сохраняет формат, ошибки, состояние, порядок и гарантии времени жизни |
| ISP | `IGamePluginRegistration` объединяет отдельные контракты для команд, сервисов, снимков и фаз. `ICommandContribution` использует только регистрацию команд | Компонент получает ровно те возможности, которые вызывает |
| DIP | Предметные команды принимают интерфейсы и типизированные делегаты. Реализации выбираются в композиции DI, профиля или игрового IoC | Предметный код не разрешает конкретный поставщик напрямую через IoC |

Паттерн выбирается по существующей ответственности. При добавлении нового поведения предпочтительный путь — зарегистрировать новую команду, стратегию, адаптер или модуль. Проверяйте через штатную точку входа вместе с негативным сценарием, а для изменений игрового состояния — также через снимок и восстановление.

Практические проверки: [SubstitutionTests](../../Server/Platform.Tests/SubstitutionTests.cs), [NamedOperationTests](../../Server/Platform.Tests/NamedOperationTests.cs), [ProfileTests](../../Server/Platform.Tests/ProfileTests.cs), [RuntimeBoundaryTests](../../SpaceBattle/SpaceBattle.PluginTests/RuntimeBoundaryTests.cs), [CounterHttpTests](../../SpaceBattle/SpaceBattle.PluginTests/CounterHttpTests.cs).

Продолжение — [как подключить плагин к ядру](14-plugin-guide.md).
