# SpaceBattle через UniversalHost

## Сборка и проверка

Понадобятся .NET 10 SDK с ASP.NET Core и Python 3. Из корня репозитория выполните команды в PowerShell. Укажите новый каталог, чтобы в поставку не попали DLL предыдущей сборки.

```powershell
python scripts/publish_spacebattle.py ../universal-battle
python SpaceBattle/SpaceBattle.PluginTests/check_universal_battle.py ../universal-battle
```

Проверка запускает сервер на loopback в двух временных копиях поставки. В первой проверяет авторизацию, создание флотов, отказ в ручном приказе и согласование правил автоматического боя. Во второй снимает запрет на прямые приказы только для тестового процесса, отправляет выстрел и ждёт победы p1. Docker в этих проверках не используется.

## Запуск

```powershell
Set-Location ../universal-battle
$env:Server__Jwt__Secret = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
dotnet exec --runtimeconfig SpaceBattle.Http.runtimeconfig.json UniversalHost.dll --serve modules/server.json --urls http://127.0.0.1:5080
```

Секрет из примера подходит для одного локального запуска. Настройте у издателя токенов тот же ключ. При смене ключа ранее выпущенные JWT перестанут проходить проверку. Проверить доступность можно запросом GET /rule-library. Для остановки нажмите Ctrl+C.

Запускайте команду из каталога публикации. Так сервер найдёт appsettings.json и игровые пакеты. Файл runtimeconfig подключает ASP.NET Core к процессу. Скрипт выбирает профиль full и включает автоматические бои, запись партий и локальные игры.

## Партия двух программ

1. Настройте доступ игроков p1 и p2 и получите для них JWT одной партии. Публикация не создаёт учётных записей.
2. Подготовьте Docker на сервере и загрузите программу каждого игрока по [инструкции](10-player-programs.md).
3. Создайте лобби через POST /games/{game}/rules/lobby с телом ["p1","p2"]. Передайте AutomaticBattle.json в PUT /games/{game}/rules. Для других участников замените оба ключа в Fleet.Starting.fleets.
4. Под каждым JWT подтвердите одну и ту же версию через POST /games/{game}/rules/{version}/confirm. Вызовите POST /games/{game}/rules/{version}/start.
5. Читайте состояние через GET /games/{game}/state и результат через GET /games/{game}/result. Прямые приказы игроков по умолчанию запрещены.

## Границы модулей

HostedProfile служит фасадом загрузки. Он открывает профиль, собирает модули через ProfileBuilder и получает IHostedApplication из контейнера. Для нового сервера реализуйте Run, зарегистрируйте реализацию в IApplicationModule с Lifetime.Process и опубликуйте собственный профиль. Run вызывается один раз и возвращает управление при остановке. Затем хост освобождает область процесса и пакеты.

SpaceBattleServer адаптирует штатную точку входа SpaceBattle.Http. Сервер работает в процессе UniversalHost и сохраняет свой жизненный цикл, игровой IoC, правила, снимки и HTTP API. Журнал отдельных команд IApplication в этом режиме не ведётся. Tenant, Instance и Owner из общего формата установки не задают права игроков или владельца партии. Консольный режим Ledger и Tickets остаётся доступен.

Используйте доверенный каталог публикации. modules/server.json фиксирует имя, версию и SHA-256 адаптера. Эта проверка не охватывает все DLL сервера и настройки. После изменения сборки повторите публикацию в новый каталог.
