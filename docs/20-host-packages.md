# Подключаемые пакеты HTTP-сервера

Хост собирает службы до создания приложения. После сборки каждый IHttpRouteModule получает приложение для регистрации маршрутов. Контракты находятся в SpaceBattle.Http.Contracts, пространство имён SpaceBattle.Http сохранено. Ранее опубликованные интерфейсы доступны через перенаправление типов из сборки хоста.

## Выбор пакетов

Server:HostPlugins содержит именованные пути к доверенным DLL. Относительные пути вычисляются от AppContext.BaseDirectory. Эти пакеты регистрируются первыми, поэтому могут предоставить реализации до штатных TryAdd. Загрузчик находит все открытые конкретные классы IHttpHostModule с открытым конструктором без параметров. Повтор одного типа в нескольких источниках даёт одну регистрацию. Отсутствие запрошенной сборки или подходящего модуля прерывает запуск. Код DLL получает права процесса сервера.

Штатный пакет включён по умолчанию. Значение false в Server:Modules отключает его автоматическую загрузку. Если та же DLL явно указана в HostPlugins, удалите и эту запись. Для отключения в PowerShell до запуска задайте переменную окружения соответствующего процесса.

| Переменная | Сборка | Что пропадает при отключении |
|---|---|---|
| Server__Modules__Lobby | GameLobbyHost.dll и GameLobbyPlugin.dll | Лобби, предложения, подтверждения, запуск, предварительный просмотр и /rules/live |
| Server__Modules__PeerTransfer | PeerTransferHost.dll | POST /games/{id}/transfer, /operations/transfers, /internal/game-transfers и фоновая очистка подготовок |
| Server__Modules__Projections | GameProjectionHost.dll | GET /games/{game}/state и /result |
| Server__Modules__PlayerTokens | PlayerTokenHost.dll | POST /auth/player-token. Проверка уже выданных JWT остаётся в сервере. |
| Server__Modules__PlayerPrograms | PlayerProgramHost.dll | Список языков, загрузка программы и исполнение хода. Отключает также штатную загрузку DockerProgramHost. |
| Server__Modules__Docker | DockerProgramHost.dll | Контейнерные языки и фоновая служба контейнеров. Без других поставщиков GET /programs/languages возвращает пустой массив. |

В HostPackage.props запись SpaceBattle.HostRequires.Docker задаёт обязательный переключатель PlayerPrograms. Проверяются непосредственно перечисленные переключатели штатного пакета. Для внешних модулей зависимости обеспечивает профиль запуска. Если используются автоматические бои, оставьте API программ и поставщика языков включёнными. Альтернативный поставщик для автоматического боя регистрирует IProgramSessionLimits и языки IPlayerProgramSessionLanguage. Отключение Docker не включает запуск загруженного кода на машине сервера.

При прямом использовании DockerPlayerProgramSandbox, DockerSessionProgramSandbox или DockerProgramSessionHost из стороннего проекта добавьте ссылку на DockerProgramHost и пересоберите проект. Общие интерфейсы песочницы и процесса доступны через SpaceBattle.Http.Contracts.

## Лобби и согласование правил

Штатная поставка включает обе библиотеки. Чтобы запустить сервер без комнат, установите `Server__Modules__Lobby=false` и исключите явную загрузку `GameLobbyHost` из `Server:HostPlugins`. Если используется `LocalGamesHost`, отключите его либо предоставьте собственный `IGameRuleRooms`. Архив результатов работает и без службы очистки лобби. Маршрут `GET /rule-library` остаётся доступен.

Клиентам HTTP не нужно менять адреса. При прямых ссылках на `GameRulesLobby` подключите `GameLobbyPlugin`, а для `GameRuleRooms`, `RulePreviewHostingStartup` или `GameRuleEndpoints` подключите `GameLobbyHost` и пересоберите потребителей. Пространства имён сохранены. [Подробности согласования](architecture/04-rules.md).

## Перенос партии и остановка сервера

`PeerTransferHostModule` регистрирует сетевой адаптер `HttpRemoteServer` для `IRemoteServer`, обработчики протокола, маршрут игрока и проверку параметров `ServerTransfer`. Операторские маршруты регистрирует второй модуль той же DLL. Если сторонний проект напрямую использовал класс `OperatorTransferHostingStartup`, ему нужна ссылка на `PeerTransferHost` и пересборка. Отдельно подключать этот класс в штатном приложении не требуется.

Для фоновой работы, которая должна завершиться до выключения игрового сервера, модуль реализует `IHttpServerLifecycleModule`. Обычные зависимости регистрируются в `Configure`. После регистрации `ServerLifetime` хост вызывает `RegisterAfterServer` на том же экземпляре модуля. При стандартной последовательной остановке .NET вызывает службы в обратном порядке. Сначала `TransferExpiryService` отменяет незавершённые подготовки, затем останавливается сервер. Обычным модулям достаточно `IHttpHostModule`.

Для запуска без сетевого переноса установите `Server__Modules__PeerTransfer=false` и уберите явную запись DLL из `Server:HostPlugins`, если она есть. Секция `ServerTransfer` при этом не используется штатным пакетом. Внутренний контракт переноса и перераспределение игр между потоками остаются доступны. См. [настройку двух процессов](07-playbook.md).

## Как добавить модуль

1. Создайте библиотеку с зависимостью от SpaceBattle.Http.Contracts и Microsoft.AspNetCore.App. Пример лежит в SpaceBattle/Plugins/GameProjectionHost.
2. Реализуйте IHttpHostModule.Configure. Зарегистрируйте службы и при необходимости один или несколько IHttpRouteModule. Для защищённых запросов используйте общую проверку доступа.
3. Для внешнего пакета укажите путь через Server:HostPlugins. Для поставки вместе с сервером добавьте рядом с проектом Plugins/<имя>/HostPackage.props по образцу GameProjectionHost и включите проект в решение. Имя каталога, проекта и DLL должны совпадать. MSBuild собирает библиотеку и копирует её в выходной каталог и публикацию без ссылки из кода хоста.
4. Проверьте запуск без файла при выключенном пакете, ответы маршрутов при включённом и неизменность авторизации остальных запросов.

## Границы зависимостей

| Проект | Зависимость при сборке | Что происходит при запуске |
|---|---|---|
| SpaceBattle.Http.Contracts | SpaceBattle.Lib и ASP.NET Core | Предоставляет общие типы маршрутов и сервисов. Сам приложение не запускает. |
| SpaceBattle.Http | Библиотека и контракты. Штатные проекты собираются с ReferenceOutputAssembly=false | Читает конфигурацию, загружает выбранные DLL и вызывает Configure до сборки приложения. |
| HTTP-плагины | Контракты и необходимые предметные библиотеки | Контейнер предоставляет сервисы. Например, BattlePresentationHost запрашивает IGameRoomCleanup для освобождения лобби после боя. |
| SpaceBattle.Tests | Прямые ссылки на тестируемые пакеты | Проверяет реализацию, включая классы контейнерной среды. Эти ссылки не входят в опубликованный сервер. |

Модули LocalGamesHost, AutomaticProgramBattleHost, ServerDashboard, BattlePresentationHost и BattlePlaybackHost собираются без ссылки на исполняемый проект. Их пути задаются отдельно. Для LocalGamesHost нужен поставщик IPlayerTokenIssuer. Если штатная выдача токенов отключена, зарегистрируйте альтернативу или исключите этот модуль.

## Проверка поставки

В корне репозитория после сборки решения выполните команды для Kestrel. Выберите пустой каталог вывода.

~~~powershell
dotnet publish SpaceBattle/SpaceBattle.Http -c Release --no-build -p:IsTransformWebConfigDisabled=true -o ./published-host
python SpaceBattle/SpaceBattle.PluginTests/check_published_host.py ./published-host
~~~

Проверка создаёт две временные копии поставки. Первая содержит все шесть пакетов (семь DLL). Во второй нет их DLL и выключены Projections, PlayerTokens, PlayerPrograms, PeerTransfer и Lobby. В обоих процессах POST /messages без токена должен возвращать 401. Во втором процессе отключённые маршруты должны возвращать 404. Этот тест не проверяет развёртывание под IIS и реальный запуск контейнеров.
