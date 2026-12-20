# 12. Универсальная платформа и исполнение приложений

Актуально для дерева `main` после слияния [PR #202–209](https://github.com/stwz13/SpaceBattle/pull/209), ревизия [f9b0531](https://github.com/stwz13/SpaceBattle/tree/f9b0531421ef41c05606900ddfabff17ca57ef83).

## 12.1. Назначение и границы

Репозиторий содержит игровую систему SpaceBattle и переиспользуемую платформу для подключаемых приложений. Платформа умеет собирать профиль из модулей, проверять зависимости, последовательно исполнять запросы, хранить журнал, восстанавливать состояние и передавать владение экземпляром. Ledger и Tickets демонстрируют работу с прикладными состояниями, отличными от игрового мира.

В SpaceBattle сохраняются собственные партии, серверные потоки, игровые IoC-скоупы и механики. Общий контракт `IApplicationModule` используется для подготовки как прикладных, так и игровых пакетов. После подготовки они передают свои декларации соответствующему исполнителю. Поэтому доступны два сценария запуска, каждый со своими входами и правилами хранения.

~~~mermaid
flowchart TB
    subgraph game["Игровой сервер"]
        http["SpaceBattle.Http"] --> hc["SpaceBattle.Http.Contracts"]
        http --> lib["SpaceBattle.Lib"]
        gp["Игровые DLL"] --> integration["SpaceBattle.GameIntegration"]
        integration --> contractsGame["Game.Contracts / Game.ModuleRuntime"]
        integration --> lib
        integration --> loader["Platform.Loader"]
    end
    subgraph general["Универсальные приложения"]
        cli["UniversalHost"] --> exec["Adapters.Execution"]
        cli --> loader
        registry["RegistryHost"] --> bridge["Adapters.Http"]
        bridge --> exec
        apps["Applications.Ledger / Applications.Tickets / Adapters.Extensions"] --> sdk["Platform.Contracts"]
    end
    lib --> rt["Platform.Runtime"]
    exec --> rt
    loader --> sdk
    rt --> sdk
~~~

Стрелки внутри схемы показывают основные направления использования сборок и загрузки расширений. Игровые DLL ссылаются на необходимый уровень контрактов, а интеграционный слой обнаруживает их при подготовке. Фактические прямые ссылки заданы файлами проектов и проверяются аудитом границ.

| Сборка | Ответственность | Основные контракты и реализации |
| --- | --- | --- |
| [Platform.Contracts](../../SpaceBattle/Platform.Contracts/Platform.Contracts.csproj) | SDK модулей, прикладные вызовы, результаты, операции, версии и времена жизни | `IApplicationModule`, `IModuleRegistration`, `IHandler`, `IApplication`, `IEndpoint`, `IOperation` |
| [Platform.Runtime](../../SpaceBattle/Platform.Runtime/Platform.Runtime.csproj) | Сборка графа зависимостей, области жизни, последовательные вызовы, очереди, серверные потоки, хэширование | `ProfileBuilder`, `ApplicationProfile`, `ProfileScope`, `SerialInstance`, `Server`, `ICommand` |
| [Platform.Loader](../../SpaceBattle/Platform.Loader/Platform.Loader.csproj) | Поиск точек входа и загрузка сборок через контекст пакета | `ApplicationModuleDiscovery`, `ApplicationPackage`, `PackageLoadContext` |
| [Adapters.Execution](../../SpaceBattle/Adapters.Execution/Adapters.Execution.csproj) | Исполнение прикладных операций, журнал, восстановление, переезд владельца, доставка событий | `Instance`, `RequestDispatcher`, `OperationExecutor`, `JournalRecovery`, `InstanceLifecycle` |
| [Adapters.Http](../../SpaceBattle/Adapters.Http/Adapters.Http.csproj) | HTTP-адаптер вызова и реестр для удалённого хранения | `HttpBridge`, маршруты реестра |
| [UniversalHost](../../SpaceBattle/UniversalHost/UniversalHost.csproj) | Консольный хост прикладных DLL, конфигурация установки и команды оператора | `InstallationPackages`, `ManagementProfile`, `ManagementCommands` |
| [RegistryHost](../../SpaceBattle/RegistryHost/RegistryHost.csproj) | Отдельный ASP.NET Core процесс реестра хранения | API реестра, проверка токена узла |
| [Game.Contracts](../../SpaceBattle/Game.Contracts/Game.Contracts.csproj) | Независимый от игрового движка API для описания игры | `IGameModule`, `IDataGameModule`, `IGameModuleBuilder`, `IMatchRules` |
| [Game.ModuleRuntime](../../SpaceBattle/Game.ModuleRuntime/Game.ModuleRuntime.csproj) | Адаптация типизированных деклараций и возможностей SDK игры | `JsonModuleAdapter`, возможности правил и расписаний |
| [SpaceBattle.GameIntegration](../../SpaceBattle/SpaceBattle.GameIntegration/SpaceBattle.GameIntegration.csproj) | Преобразование игровых экспортов в декларации игровых пакетов через общий модульный профиль | `GamePackageReader`, `GameApplicationModule`, `GameModuleSource`, `IGamePluginSource` |
| [SpaceBattle.Lib](../../SpaceBattle/SpaceBattle.Lib/SpaceBattle.Lib.csproj) | Предметное ядро игровых партий | `GameRuntime`, `GamePluginPackage`, `GamePluginScope`, `IGameItem`, игровые IoC-регистрации |

Нейтральные сборки не требуют игровых типов. Это позволяет опубликовать `UniversalHost` и выполнить Ledger в отдельном каталоге без SpaceBattle, Game.Contracts и ASP.NET Core. Сборки игр с собственным SDK могут зависеть только от Game.Contracts. Для расширения существующего боя через низкоуровневые ключи используется SpaceBattle.Lib.

Исходники проверок и правила разрешённых прямых ссылок находятся в [check_boundaries.py](../../SpaceBattle/SpaceBattle.PluginTests/check_boundaries.py), [RuntimeBoundaryTests.cs](../../SpaceBattle/SpaceBattle.PluginTests/RuntimeBoundaryTests.cs) и [check_install.py](../../SpaceBattle/Platform.Tests/check_install.py).

## 12.2. Профиль модулей и области жизни

Модуль реализует [IApplicationModule](../../SpaceBattle/Platform.Contracts/IApplicationModule.cs), указывает уникальный `Id`, поддерживаемый `SdkVersion = 1` и объявляет поставщиков через `Configure(IModuleRegistration)`.

[ProfileBuilder](../../SpaceBattle/Platform.Runtime/ProfileBuilder.cs) обходит модули и вложенные группы в порядке добавления. Группа `IModuleGroup` позволяет собирать состав из произвольного количества подмодулей. Дубли ID, циклы групп и несовместимые версии SDK останавливают сборку.

[ApplicationProfile](../../SpaceBattle/Platform.Runtime/ApplicationProfile.cs) собирает каталог по паре (тип контракта, версия). Граф конструкторных зависимостей проверяется до активации. Для одной версии и одного контракта по умолчанию необходим единственный поставщик. Коллекция разрешена, когда регистрации объявлены с `multiple: true`. Необязательная конструкторная зависимость может иметь значение по умолчанию. Атрибут `[Requires(2)]` выбирает конкретную версию зависимости.

| API регистрации | Когда применять |
| --- | --- |
| `Provide<T, TImplementation>(lifetime, version, multiple)` | Сервис с одним публичным конструктором. Зависимости объявляются параметрами конструктора и валидируются как граф |
| `ProvideFactory<T, TImplementation>(factory, lifetime, version, multiple)` | Независимая фабрика без зависимостей профиля. Например, подготовка уже найденных деклараций игровых пакетов |
| `Get<T>(version)` | Получение единственного обязательного сервиса в открытой области |
| `GetOptional<T>(version)` | Получение единственного необязательного сервиса. При отсутствии возвращается null, неоднозначность остаётся ошибкой |
| `GetAll<T>(version)` | Получение всех поставщиков в порядке регистрации. Пустая коллекция допустима |

~~~mermaid
flowchart LR
    modules["IApplicationModule / ModuleGroup"] --> builder["ProfileBuilder.Add / Build"]
    builder --> graph["ApplicationProfile: граф и план активации"]
    graph --> proc["Process"]
    proc --> instance["Instance"]
    instance --> call["Call"]
~~~

[ProfileScope](../../SpaceBattle/Platform.Runtime/ProfileScope.cs) активирует зарегистрированные сервисы своего уровня, кэширует полученные экземпляры и освобождает принадлежащие уровню ресурсы при закрытии. Закрытие выполняется в обратном порядке владения, для асинхронных ресурсов используется `StartAsync` и `DisposeAsync`.

| Lifetime | Время жизни | Пример |
| --- | --- | --- |
| Process | Один экземпляр на запущенный корневой профиль | `IApplication`, каталог операций, наблюдатель метрик |
| Instance | Один экземпляр на логический экземпляр приложения | Сервис состояния обработчика, если объявлен соответствующим модулем |
| Call | Один экземпляр на вызов | `ExecutionModule.Dispatch` |

Объект с длинным временем жизни не может иметь конструкторную зависимость от более короткого времени жизни. Синхронный запуск отклоняет сервисы, объявленные только с `IAsyncDisposable`. Для игрового IoC действуют собственные границы областей партии, см. [главу 2](02-runtime.md).

Проверки профиля и жизненного цикла находятся в [ProfileTests.cs](../../SpaceBattle/Platform.Tests/ProfileTests.cs), [FactoryRegistrationTests.cs](../../SpaceBattle/Platform.Tests/FactoryRegistrationTests.cs), [ResourceTests.cs](../../SpaceBattle/Platform.Tests/ResourceTests.cs) и [VersionTests.cs](../../SpaceBattle/Platform.Tests/VersionTests.cs).

## 12.3. Как UniversalHost подключает DLL

1. Хост читает документ [Installation](../../SpaceBattle/UniversalHost/Installation.cs). Поля `Tenant`, `Instance` и `Owner` задают принадлежность экземпляра.
2. [InstallationPackages](../../SpaceBattle/UniversalHost/InstallationPackages.cs) открывает основной пакет `Application`, прежний необязательный `Extensions` и любое количество дополнительных пакетов из `Packages`. Каждый задаётся идентификатором сборки, версией и SHA-256. Путь вычисляется от каталога файла профиля.
3. [ApplicationPackage](../../SpaceBattle/Platform.Loader/ApplicationPackage.cs) проверяет контрольную сумму и идентичность сборки, загружает её в контекст пакета и обнаруживает публичные классы `IApplicationModule` с конструктором без параметров.
4. Если основной пакет экспортирует несколько модулей, `ApplicationModule` явно задаёт ID модуля, который входит в адрес приложения. Возможность зарегистрировать несколько пакетов означает композицию зависимостей одного профиля. Для `UniversalHost` профиль должен разрешать единственный `IApplication`.
5. Хост добавляет `ExecutionModule` и `ManagementProfile`, собирает профиль всех пакетов и открывает корневую область. Независимо разрешаются `IAccess`, `ICheckpointCodec`, `IMeasurements` и `IArgumentDecoder`.
6. При штатном завершении закрываются экземпляр, профиль и загруженные пакеты. Ошибка открытия одного из пакетов освобождает ранее открытые контексты.

~~~mermaid
flowchart LR
    json["Установка JSON"] --> packages["InstallationPackages"]
    packages --> pin["SHA-256, имя, версия DLL"]
    pin --> discovery["ApplicationModuleDiscovery"]
    discovery --> profile["ProfileBuilder"]
    profile --> app["IApplication + INamedOperation"]
    profile --> access["IAccess / ICheckpointCodec"]
    profile --> decoder["IArgumentDecoder / IMeasurements"]
    profile --> cli["ManagementProfile"]
    app --> instance["Instance"]
    access --> instance
    decoder --> instance
~~~

При отсутствии соответствующих поставщиков используются `LocalAccess`, `JsonCheckpoint`, `JsonArgumentDecoder` и отсутствие наблюдателя метрик. Состав и порядок пакетов включаются в отпечаток установки. Установка в прежнем формате сохраняет прежний алгоритм отпечатка. Смена состава или отпечатка в уже заведённом журнале требует осознанной миграции данных.

[Program.cs](../../SpaceBattle/UniversalHost/Program.cs) · [InstallationTests.cs](../../SpaceBattle/Platform.Tests/InstallationTests.cs) · [CapabilityTests.cs](../../SpaceBattle/Platform.Tests/CapabilityTests.cs).

## 12.4. Как прикладной вызов доходит до состояния

SDK разделяет данные приложения и операцию. `IApplication` объявляет тип состояния, начальное значение, проверку инвариантов и словарь операций. `IOperation` объявляет тип входа, признак запроса чтения, проверку доступа и применение операции. Ledger и Tickets получают зарегистрированные `INamedOperation[]` и собирают словарь по их именам. Операции должны быть детерминированными на основе состояния и `CallContext`, так как журнал может быть воспроизведён при восстановлении.

~~~mermaid
sequenceDiagram
    autonumber
    participant Client as Клиент / HttpBridge
    participant Instance
    participant D as RequestDispatcher
    participant Store as IJournalStore
    participant Recovery as JournalRecovery
    participant Exec as OperationExecutor
    Client->>Instance: Invoke(subject, Request)
    Instance->>D: Вызов в SerialInstance
    D->>D: Распознать операцию и преобразовать вход
    D->>Store: Проверить владельца, доступ, ID и отпечаток
    Store-->>D: Прежний результат или принятая команда
    alt Новая команда
        D->>Recovery: Recover()
        Recovery->>Store: Взять команду без результата
        Recovery->>Exec: Apply(журнал, запись)
        Exec->>Exec: Копия состояния, доступ, Expected, Apply, Validate
        Exec-->>Recovery: Новое состояние и Reply либо отказ
        Recovery->>Store: Зафиксировать результат и состояние
        D->>Store: Прочитать итог или Pending
    end
    D-->>Instance: Reply
    Instance-->>Client: Reply
~~~

Для операции чтения (`Query = true`) диспетчер получает согласованную пару «состояние и версия» из хранилища, проверяет `Permission.View` и право на конкретную операцию, затем выполняет её над отдельной копией вне транзакции хранилища. Запрос чтения не добавляет запись в журнал и не увеличивает версию.

Для операции изменения `Request.Id` является ключом поручения. Диспетчер декодирует аргументы, записывает канонический JSON и рассчитывает отпечаток запроса. Повтор того же ID с тем же субъектом и содержимым возвращает сохранённый исход либо состояние ожидания. Изменение содержимого ведёт к конфликту, подмена субъекта — к отказу доступа. Повторное чтение исхода выполняется запросом `GetOperation` с исходным ID.

Успешная команда фиксирует новое состояние, версию и ответ вместе. При ошибке над переданной копией состояние журнала остаётся прежним. Ошибки `Internal` и `Canceled` переводят журнал в карантин, который оператор может снять через `resume` после проверки. При восстановлении из записи аргументы читаются из канонического JSON, независимо от внешнего декодера.

[RequestDispatcher](../../SpaceBattle/Adapters.Execution/RequestDispatcher.cs) · [OperationExecutor](../../SpaceBattle/Adapters.Execution/OperationExecutor.cs) · [JournalRecovery](../../SpaceBattle/Adapters.Execution/JournalRecovery.cs) · [NamedOperation](../../SpaceBattle/Platform.Contracts/NamedOperation.cs).

## 12.5. Хранение и жизненный цикл экземпляра

[Instance](../../SpaceBattle/Adapters.Execution/Instance.cs) является входным фасадом, а его компоненты разделены по обязанностям.

| Компонент | За что отвечает |
| --- | --- |
| `RequestDispatcher` | Очередь, декодирование входа, чтение и приём поручения, результат по ID |
| `OperationExecutor` | Разрешение операции, проверка версии и доступа, выполнение копии состояния |
| `JournalRecovery` | Доведение принятых поручений до результата, проверка и воспроизведение истории |
| `InstanceLifecycle` | Экспорт, восстановление, подготовка и завершение переноса, доставка, снятие карантина |
| `JournalAccess` | Адрес, отпечаток пакета, владелец и проверка разрешений |
| `ExecutionObserver` | Метрики с изоляцией ошибок наблюдателя |

Данные журнала связаны с адресом `Address(Application, Tenant, Instance)`, отпечатком установки и владельцем `Owner(Node, Generation)`. Для долговременного исполнения существует `FileStore` либо `RemoteStore`, обращающийся к RegistryHost. `MemoryStore` предназначен для недолговременных данных и тестов; режим durable требует долговременного хранилища.

На подготовке переноса сохраняется объект Move. Принимающая сторона проверяет идентичность адреса, пакета, источника, контрольную сумму состояния и новое поколение владельца. После фиксации решения прежний владелец теряет возможность записывать журнал. При обрыве подтверждения решение можно получить повторно по ID. Архитектура доставки событий — at least once, получатель обязан дедуплицировать события по стабильному ключу.

Снимки секционированного приложения описываются `ISectionedApplication.Sections`. При записи каждая секция узнаваема по модулю, имени и версии схемы. Перед публикацией восстановленные данные проверяются приложением и сверяются с журналом. Формат JSON является штатным, XML применяется как сменный контейнер кодирования документа через `ICheckpointCodec`.

[Journal.cs](../../SpaceBattle/Adapters.Execution/Journal.cs) · [RemoteStore.cs](../../SpaceBattle/Adapters.Execution/RemoteStore.cs) · [ModuleSnapshots.cs](../../SpaceBattle/Adapters.Execution/ModuleSnapshots.cs) · [InstanceLifecycle.cs](../../SpaceBattle/Adapters.Execution/Lifecycle.cs). Подробности форматов, команд оператора и гарантий приведены в [universal-execution.md](../universal-execution.md), [prepared-transfer.md](../prepared-transfer.md) и [section-checkpoints.md](../section-checkpoints.md).

## 12.6. Как эта платформа связана с игровыми пакетами

[GamePackageReader](../../SpaceBattle/SpaceBattle.GameIntegration/GamePackageReader.cs) работает с той же моделью профиля. Публичный экспорт `IApplicationModule` регистрирует `IGamePluginSource` напрямую. Публичные экспорты `IGamePlugin`, `IGameModule` и `IDataGameModule` распознаются каталогом адаптеров и подключаются через `GameApplicationModule`.

~~~mermaid
flowchart LR
    dll["Игровая DLL"] --> reader["GamePackageReader"]
    reader --> legacy["IGamePlugin / IGameModule / IDataGameModule"]
    reader --> modern["IApplicationModule"]
    legacy --> adapter["GameApplicationModule"]
    adapter --> profile["ProfileBuilder"]
    modern --> profile
    profile --> source["IGamePluginSource.Create"]
    source --> pack["GamePluginPackage.Prepare"]
    pack --> scope["GamePluginScope конкретной партии"]
    scope --> queue["Очередь игровых команд и тики"]
~~~

Профиль подготовки открывается и освобождается при чтении DLL. Полученный `GamePluginPackage` содержит декларации, а игровая область создаёт и хранит состояние механик в конкретной партии. Созданные декларации должны оставаться пригодными для использования после закрытия профиля подготовки. Сами игровые объекты, таймеры и записи состояния зависят от игрового жизненного цикла.

Таким образом, добавление новой игры использует общий контракт модульной регистрации, совместимость прежних игрового API и существующие правила авторизации, паузы, тика и восстановления.

Демонстрация нового входа — [ProfileLampProbe](../../SpaceBattle/PluginFixtures/ProfileLampProbe/ProfileLamp.cs), старого типизированного входа — [CounterProbe](../../SpaceBattle/PluginFixtures/CounterProbe/Counter.cs). Для подробной инструкции по сборке и проверке см. [главу 14](14-plugin-guide.md).
