# Проверка независимости игрового ядра

Эталон серии — [25ddda0](https://github.com/stwz13/SpaceBattle/commit/25ddda0739c3aa9b101081f10aa363f0875cd4c5).
CounterHttpTests сохраняет запущенную партию и продолжает её на другом экземпляре сервера. Для восстановления нужен манифест moduleVersions.

## Подключение игры

Пакет реализует IGameModule и ссылается на Game.Contracts. Метод OwnedItem задаёт объект владельца, State создаёт независимое состояние партии. Command, Project и Snapshot привязывают операции к этому состоянию. Для счётчика новых методов контракта не потребовалось. Выбор единственного участника через Single сохраняет прежнее правило доступа. Для многопользовательской игры модуль дополнительно проверяет переданный идентификатор игрока.

[ScoreProbe](../SpaceBattle/PluginFixtures/ScoreProbe) — самостоятельный пример. Его проект собирается отдельно от решения. Положите рядом DLL и profile.json. Последний аргумент сценария проверки задаёт путь к профилю. Сценарий переносит DLL в копию готовой поставки и передаёт хосту Server__GamePlugins__Packages__<имя>. Новые примеры могут передать тот же набор полей без изменения хоста. Загружайте только доверенные сборки. Игровые DLL исполняются в процессе сервера, а программы игроков требуют отдельного изолированного исполнителя.

## Проверка из корня репозитория

Нужны .NET 10, Python 3 и пустая папка artifacts. В PowerShell 7 включите остановку при ошибке.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
dotnet test SpaceBattle/SpaceBattle.slnx -c Release --collect:"XPlat Code Coverage"
dotnet publish SpaceBattle/PluginFixtures/CoreProbe -c Release -o artifacts/core
python SpaceBattle/SpaceBattle.PluginTests/check_core.py artifacts/core
dotnet artifacts/core/CoreProbe.dll
dotnet publish SpaceBattle/SpaceBattle.Http -c Release -p:IsTransformWebConfigDisabled=true -o artifacts/full
dotnet publish SpaceBattle/SpaceBattle.Http -c Release -p:PortableGames=true -p:IsTransformWebConfigDisabled=true -o artifacts/portable
dotnet publish SpaceBattle/SpaceBattle.Http -c Release -p:PortableGames=true -p:JwtAuthentication=false -p:IsTransformWebConfigDisabled=true -o artifacts/session
dotnet build SpaceBattle/PluginFixtures/SessionProbe -c Release
dotnet build SpaceBattle/PluginFixtures/ScoreProbe -c Release
python SpaceBattle/SpaceBattle.PluginTests/check_game_profiles.py artifacts/portable artifacts/full SpaceBattle/SpaceBattle.PluginTests/bin/Release/net10.0 artifacts/session SpaceBattle/PluginFixtures/SessionProbe/bin/Release/net10.0/SessionProbe.dll SpaceBattle/PluginFixtures/ScoreProbe/bin/Release/net10.0/profile.json
```

CoreProbe регистрирует макрокоманду и закрывает сетевой доступ. Проверка сверяет DLL и граф зависимостей до запуска. Сценарий HTTP выводит SHA256 движка для каждого запуска. В CI отчёт Cobertura и эталонный снимок доступны в артефакте core-validation с SHA ветки. Журнал шагов содержит вывод загрузки и выполнения.

Для демонстрации запустите тесты с фильтром `FullyQualifiedName~Flight_Continues|FullyQualifiedName~Replay_Keeps|FullyQualifiedName~CounterHttpTests|FullyQualifiedName~RuntimeBoundaryTests`. Первый сценарий управляет шагами явно и проверяет результат через HTTP. Второй сравнивает автоматические партии по кадрам. Отрицательный контроль отклоняет настоящую ссылку CounterProbe.dll → Game.Contracts при пустом списке разрешений и проверяет диагностическое сообщение.

## Совместимость и откат

| Владелец | Поддерживаемый путь | Условие удаления |
|---|---|---|
| BattleContracts | Используйте типизированные ключи BattleServices и объявленный срок жизни. | Пересоберите пакеты со старыми ключами. |
| Фабрики мира | IGameWorldFactory создаёт IGameWorld. | Используйте GameWorldDependencies. |
| RuleLibraryHost | ChessProbe использует IGamePlugin. CounterProbe и LampProbe используют Game.Contracts. | Переход последнего модуля старого формата. |
| JwtPlayerAdapter | Для прямого JWT-сервера вызывайте JwtServerComposition.Create. Для ручной регистрации сначала вызовите JwtServerComposition.RegisterFactory(). При другом поставщике задайте UseTokenValidator. | Все клиенты явно передают валидатор и не используют старую регистрацию. |
| FleetOrdersHost и PlayerPrograms | Передавайте IProgramOrderMapper явно. Старый конструктор создавайте синхронно внутри FleetProgramOrderMapper.CreateLegacy(() => new ProgramOrderSender(receiver)). Для проекций ProgramGameComposition.Turn есть резервное чтение GameProjections.ProgramTurn. | Последний профиль передаёт стратегию и публикует новый ключ. |

Пакет движения по умолчанию проверяет и списывает топливо. Для отключения задайте JSON `{"consumeFuel":false}` в Server:GamePlugins:Settings под идентификатором пакета. Для столкновений RegisterOrder принимает ключи реакций по приоритету. При сбое реакции транзакция откатывается. Ошибка удаления после успешного действия передаётся вызывающему коду, уже записанное действие сохраняется. Повторять весь контакт без проверки состояния нельзя.

Типы движения, топлива, столкновений и исполнения программ сменили сборки. Клиентам со ссылками на эти типы нужна пересборка. До неё используйте согласованный комплект 25ddda0. Для отката остановите приём команд, сохраните данные, верните профиль, хост, ядро и пакеты той же версии и восстановите проверенный совместимый снимок. Снимки неизвестной старой версии игры требуют своего пакета. Снимки без версий модулей отклоняются.

Актуальные детали платформенной композиции и прямого игрового модуля собраны в [главе 12](architecture/12-platform.md) и [инструкции подключения](architecture/14-plugin-guide.md).

## Общий профиль подключения игр

GamePackageReader обнаруживает модули IApplicationModule тем же ApplicationModuleDiscovery, который используют пакеты универсального хоста. Прежние экспорты IGamePlugin, IGameModule и IDataGameModule преобразует GameApplicationModule. Профиль собирает IGamePluginSource и передаёт созданные декларации в прежний GamePluginPackage.Prepare. Новый игровой пакет может напрямую реализовать IApplicationModule, зарегистрировать GameModuleSource<TModule> как IGamePluginSource с multiple: true и предоставить обычный IGameModule. Профиль существует только на этапе подготовки; созданные декларации сохраняют собственный игровой жизненный цикл.
