# Миграция профилей после #242

## Запуск

В корне репозитория выберите новый каталог публикации. Пример для PowerShell и .NET 10.

```powershell
python scripts/publish_spacebattle.py artifacts/host-demo
Set-Location artifacts/host-demo
dotnet exec --additional-deps SpaceBattle.Lib.deps.json UniversalHost.dll --shared modules/shared.json data operator demo
```

В локальной консоли отправляйте по одному объекту на строку. Путь для снимка должен быть свободен.

```jsonl
{"Target":"demo","Operation":"save","Path":"demo.snapshot","Hosted":true}
{"Target":"server","Operation":"add-worker"}
{"Target":"Thread-2","Operation":"remove-worker"}
```

Конец входного потока завершает консоль. В modules/shared.json поле Hosted указывает на local.json относительно каталога профиля. В local.json список Packages пуст. Аргумент demo задаёт партию. При двух начальных потоках добавленный поток получает идентификатор Thread-2.

Для HTTP используйте прежний modules/server.json с пакетом транспорта. Перед запуском задайте Server__Jwt__Secret через окружение процесса.

```powershell
dotnet exec --runtimeconfig SpaceBattle.Http.runtimeconfig.json --additional-deps SpaceBattle.Http.deps.json UniversalHost.dll --serve modules/server.json --urls http://127.0.0.1:5000
```

## Путь команды

1. UniversalHost создаёт общий WorkerHost. Приложению доступен WorkerAccess. В режиме --serve параметры пула находятся в Workers, в --shared они находятся в корне профиля.
2. SpaceBattleApplication создаёт игровую сессию и запускает её до открытия слушателей. Адаптер HTTP принимает POST /messages и проверяет токен. Приёмник проверяет команду и права игрока.
3. Команда попадает в очередь партии. Игровой обработчик разрешает Messages.Command.<имя> в области этой партии. Работник исполняет команды в пределах кванта. Подтверждение приёма сообщения не гарантирует игровой результат. Публикацию наблюдаемых изменений выполняют подключённые модули проекций и квитанций.
4. При завершении владельца закрываются слушатели, останавливается сессия и освобождаются её зависимости. Пул завершает работу после всех приложений.

## Совместимость

Пересоберите пакеты с изменёнными контрактами и заново сформируйте профили с контрольными суммами. См. [IBattleTransport и IBattleComposition](15-battle-session.md), [StartRequestSession и IRequestSession](16-addressed-modules.md), [IWorkerCapacity](17-worker-removal.md), [типы остановки](18-stop-migration.md). Правила [игровых областей](19-scoped-commands.md) и [изоляции](20-isolation.md) действуют для всех профилей.

## Проверка границ

Из корня запустите `python SpaceBattle/SpaceBattle.PluginTests/check_boundaries.py edges.json`. Проверка анализирует прямые ссылки проектов и явные конструкции в исходниках. ExecutionBoundaryTests проверяет ссылки на конструкторы и фабрики в собранных DLL. Динамическая загрузка произвольного кода требует отдельной проверки пакета.
