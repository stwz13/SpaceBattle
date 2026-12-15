# Локальная дуэль и серверные модули

Для запуска из корня `SpaceBattle` понадобятся .NET SDK 10, Python 3.10+ в `PATH` и PowerShell 7.2+. Для программ игроков нужен запущенный Docker в режиме Linux-контейнеров. Загрузите образ выбранного языка.

```powershell
docker pull python:3.12-alpine
docker pull node:22-alpine
./scripts/Start-LocalGame.ps1 -Dashboard
```

Скрипт собирает библиотеки из `SpaceBattle/Plugins/PluginLibraries.slnx` и запускает штатный `SpaceBattle.Http` на `http://127.0.0.1:5000`. Он печатает временные пароли для `alice` и `bob`. Сеанс на локальном стенде действует один час. Программы запрашиваются по готовности очередного раунда. Параметр `-CleanupRetryInterval` (прежнее имя `-TurnInterval`) задаёт только задержку повторной очистки сессий при ошибке. Параметр `-NoBuild` использует готовые Release-сборки.

При автоматической дуэли первый раунд поднимает два контейнера `spacebattle-program-*`. Следующие раунды запускают процессы в тех же контейнерах. По завершении боя, после запроса на прерывание или при снятии снимка сервер удаляет их. Число созданий и удалений можно проверить по событиям `docker events --filter type=container`, а итог и траекторию выстрела — по `GET /games/{id}/replay`. [Условия переиспользования и восстановление после сбоя](10-player-programs.md#автоматическая-партия)

Для [пошагового боя человека и бота](10-player-programs.md#пошаговая-партия-человека-и-бота) добавьте при запуске `-AllowMixedOrders`. Источники приказов задаются в JSON партии.

Дашборд подключается флагом `-Dashboard`. В отдельном репозитории клиента запустите `node server.mjs` и откройте интерфейс игры на `http://127.0.0.1:5081/play/` или дашборд на `http://127.0.0.1:5081/dashboard/`. [Интерфейс и сценарий дуэли](https://github.com/pooryarick/SpaceBattle-client)

## Подключение к штатному HTTP-хосту

Соберите решение `SpaceBattle/Plugins/PluginLibraries.slnx` в Release. Для каждого нужного модуля задайте свой ключ в `Server:HostPlugins` с путём к DLL, например `Server__HostPlugins__Playback`. Используйте абсолютные пути к файлам в `SpaceBattle/Plugins/<модуль>/bin/Release/net10.0/`. Хост вызывает `IHttpHostModule.Configure` при запуске.

| DLL | Назначение и настройки |
| --- | --- |
| `LocalGamesHost.dll` | `/local/games` и `/local/games/from-login`. Включается через `LocalGames__Enabled=true`. `LocalGames:Players` перечисляет участников стенда. Маршруты доступны с loopback. |
| `BattlePlaybackHost.dll` | Публикует игровой пакет `battle-replay-v1`, который выбирают в правилах партии вместе с `battle-v1` и `battle-presentation-v1`. Участники получают кадры через `GET /games/{id}/replay` и могут запросить ничью через `POST /games/{id}/abort`. Записи хранятся в памяти процесса. |
| `ServerDashboard.dll` | Собирает метрики процесса и игрового цикла, обслуживает `/dashboard/api` и `/dashboard/lab/runs`. Для доступа с другого компьютера настройте HTTPS и `Dashboard__AccessKey`. |
| `AutomaticProgramBattleHost.dll` | Исполняет программы игроков по правилам автоматического боя. [Контракт программ](10-player-programs.md) |

Штатный выпуск JWT использует настройку `PlayerTokenIssuance:Lifetime`. Значение по умолчанию составляет пять минут, локальный скрипт выставляет `01:00:00`. Для другого срока задайте `PlayerTokenIssuance__Lifetime` перед запуском. Допустимый диапазон составляет от одной секунды до суток.
