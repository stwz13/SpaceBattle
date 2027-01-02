# 5. Симуляция и программы игроков

## Три разных времени

| Время | Зачем используется |
| --- | --- |
| Квант игры | Ограничивает проход обработчика по очереди команд |
| Тик | Один повторяемый шаг мировых механик. Боевой лимит отслеживается отдельными часами |
| Интервал программ | Определяет частоту следующих автоматических запусков, учитывая завершение текущего раунда программ |

`BattleRulesPlugin` устанавливает открытые макрокоманды тика. Один проход получает список предметов из хранилища и передаёт его в фазы. Сначала идёт наблюдение за готовностью и `BeforeMovement`, затем `Movement`, `Collisions`, `AfterCollisions` и определение исхода. Пакет может добавить команду к выбранной фазе с требованием порядка `after` или `before`. Штатный runtime вызывает повторяемый шаг по установленному поставщику. Часы боя идут по `TimeProvider` в модуле правил. [BattleRulesPlugin](../../SpaceBattle/Plugins/BattleRulesPlugin/BattleRulesPlugin.cs) · [BattleClock](../../SpaceBattle/Plugins/BattleRulesPlugin/BattleClock.cs) · [Пакеты штатного боя](../19-plugin-composed-battle.md)

## Движение, поворот, топливо

Позиция выражается вектором координат. `Angle` хранит числитель по модулю 8, то есть целые шаги по 45 градусов. Адаптер вычисляемой скорости связывает направление и величину скорости с вектором. Макрокоманда собирает шаг движения из проверки топлива, перемещения и расхода. Длительное движение означает зарегистрированную операцию в партии, выполняемую на последующих шагах. Выбывшие корабли перестают выполнять движение. Штатные пути выбираются из `single-step-v1` и `multi-step-v1`, которые дают разные реализации подготовки траекторий. [Угол](../../SpaceBattle/Plugins/Geometry.GameValues/ValueObjects/Angle.cs) · [Движение мира](../../SpaceBattle/Plugins/MovementPlugin/WorldMovement.cs) · [Один отрезок](../../SpaceBattle/Plugins/SingleStepPathsPlugin/SingleStepPathsPlugin.cs) · [Несколько отрезков](../../SpaceBattle/Examples/MultiStepMovementPlugin/MultiStepMovementPlugin.cs)

`RefuelCommand` работает с интерфейсами источника и получателя. Она передаёт минимум из лимита одной заправки и доступного резерва. Получатель увеличивает остаток на это количество, источник уменьшает резерв. Для отрицательных значений предусмотрен отказ. Команда контекста связывает роли с конкретными объектами. [RefuelCommand](../../SpaceBattle/Plugins/RefuelPlugin/RefuelCommand.cs) · [Подключение дозаправки](../../SpaceBattle/Plugins/RefuelPlugin/RefuelPlugin.cs)

## Снаряды, столкновения и итог

Выстрел создаёт игровой объект снаряда через адаптеры и фабрику. Мировой шаг строит отрезки движения и определяет возможные контакты. Поиск кандидатов использует две пространственные сетки с разным размером и сдвигом, границы пройденных участков и порядок исходного списка. Точная проверка контакта применяется к кандидатам. Сетки уменьшают число сравнений при разрежённом размещении. `ProcessContacts` упорядочивает пары по времени контакта и идентификаторам. Выбор получателей и действий описан в [правилах столкновений](../09-command-plugins.md#реакция-на-столкновение). [Выстрел](../../SpaceBattle/Plugins/ShootingPlugin/ShootCommand.cs) · [Индекс кандидатов](../../SpaceBattle/Plugins/CollisionPlugin/CollisionCandidateIndex.cs) · [Проверка контактов](../../SpaceBattle/Plugins/CollisionPlugin/SegmentProjectileCollisionDetector.cs) · [Тесты пространственных столкновений](../../SpaceBattle/SpaceBattle.Tests/Tests/SpatialProjectileCollisionTests.cs)

`DamagePlugin` сначала применяет урон, затем выставляет `Destroyed` при `Health <= 0`. В штатном стартовом каталоге у истребителя здоровье 1 и урон снаряда 1, поэтому обычное попадание выводит его из строя. `BattleLimitsPlugin` по умолчанию ограничивает активный бой 600 секундами, а полёт снаряда 30 секундами. Время лобби и паузы исключается из активных часов. С отдельной настройкой `shooting-v1` применяется ограничение шагов снаряда. Если из строя вышла последняя машина одной флотилии, побеждает другая. Одновременное выбытие допускает ничью. Решающее попадание обрабатывается раньше ничьей по времени. [DamagePlugin](../../SpaceBattle/Plugins/DamagePlugin/DamagePlugin.cs) · [Состав стартового флота](../../SpaceBattle/Plugins/StartingFleetPlugin/StartingFleets.json) · [Жизнь снаряда](../../SpaceBattle/Plugins/ShootingPlugin/ProjectileLifetime.cs) · [Лимиты](../../SpaceBattle/Plugins/BattleLimitsPlugin/BattleLimitsPlugin.cs)

Метеориты — опциональный пакет. При включении он периодически создаёт объекты `Meteor`, движущиеся прямолинейно. `Battle.Meteors` регулирует интервал, скорость и предел одновременно активных метеоритов в пределах серверной конфигурации пакета. Состояние таймера и объектов переживает восстановление, когда получатель имеет тот же пакет. [Метеоритное поле](../../SpaceBattle/Plugins/MeteorsPlugin/MeteorField.cs) · [Подключение и параметры](../14-meteors.md)

## Загрузка и автоматические раунды

Пользователь выбирает язык из `GET /programs/languages` и отправляет исходный текст в `PUT /players/me/program/{language}`. При загруженном `AutomaticProgramBattleHost.dll` маршрут `GET /players/me/program` показывает наличие программы и язык. Стандартное хранилище относится к серверному процессу. Для автоматического боя нужны пакет `automatic-program-battle-v1`, `Programs.Automatic: true`, стартовый состав двух игроков и обе программы до запуска. Сервер копирует версии в состояние партии. Дальнейшая загрузка влияет на будущие бои. [Правило автоматизации](../../SpaceBattle/Plugins/AutomaticProgramBattleHost/AutomaticProgramBattleRule.cs) · [HTTP-адаптер](../../SpaceBattle/Plugins/AutomaticProgramBattleHost/AutomaticProgramBattleHttpModule.cs)

В фазе `Battle.RoundOrders` сервер запрашивает решения программ вне очереди симуляции. Пока ответы не готовы, счётчик тиков стоит. После применения приказов сервер выполняет согласованное число тиков до следующего опроса. Пауза отменяет незавершённое чтение. Восстановление посреди уже начатого раунда продолжает физику без повторного чтения. [AutomaticProgramBattle](../../SpaceBattle/Plugins/AutomaticProgramBattleHost/AutomaticProgramBattle.cs) · [Регистрация фазы и снимка](../../SpaceBattle/Plugins/AutomaticProgramBattleHost/AutomaticProgramBattleMechanic.cs)

`ProgramTurnReader` формирует `gameId`, `playerId` и сведения о кораблях, к которым у программы есть разрешение чтения. Для полей объекта и секций действуют контракты проекций. Программа получает один JSON на stdin и пишет JSON на stdout. Пример входа и исходящих документов показывает протокол одной игры.

```json
{"gameId":"duel","playerId":"p1","ships":[{"id":"fleet-1-1","kind":"Ship","position":[0,0],"direction":0,"fuel":20,"ammo":4}]}
```

```json
{"id":"fleet-1-1","action":"Rotation"}
```

```json
{"id":"fleet-1-2","action":"Refuel","roles":{"Target":"fleet-1-1"}}
```

Для пропуска программа возвращает JSON `null`. В примере заправки `fleet-1-2` должен обладать возможностью источника, а право игрока проверяется на всех ролях. Поддерживаемые действия зависят от партии. Бот может отправлять диагностику в stderr. [ProgramTurnReader](../../SpaceBattle/Plugins/PlayerPrograms/ProgramTurnReader.cs) · [Протокол программ](../10-player-programs.md)

## Среда выполнения

Штатные языки — Python и JavaScript. Docker запускается на сервере. Настройки задают образы, точки входа, сценарии загрузки, время исполнения и ресурсные пределы. Исходный текст и данные хода передаются через stdin, результат читается с ограничением размера. Изоляция применяет контейнер без сети и с файловой системой только для чтения, временная запись даётся через `tmpfs`. Штатные пределы составляют 65536 байт для исходного текста, 16384 для вывода и 10 секунд для запуска. Добавить другую среду можно через `IPlayerProgramLanguage` и соответствующие регистрации, сохраняя протокол, завершение по отмене и обработку сбоев. Интеграционный тест автоматической игры использует подставную реализацию языка и проверяет исполнение двух программ без Docker. [Настройки](../../SpaceBattle/SpaceBattle.Http/appsettings.json) · [Контейнерная среда](../../SpaceBattle/Plugins/DockerProgramHost/DockerPlayerProgramSandbox.cs) · [Интеграционный тест](../../SpaceBattle/SpaceBattle.Tests/Tests/StartingFleetHttpTests.AutomaticPrograms.cs)
