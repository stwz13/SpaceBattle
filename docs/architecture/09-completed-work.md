# 9. Выполненные задачи

Реестр описывает, что вошло в `main` SpaceBattle к ревизии [`bfe7349`](https://github.com/stwz13/SpaceBattle/commit/bfe73494bdb205adb20901af06d4e9ad91b8d29a). Старые записи сохраняют порядок развития проекта. Столбец «Результат» описывает, как итог задачи используется в текущей архитектуре. Номер PR подтверждает этап интеграции и открывает дифф. Если функциональность позднее переехала в плагин, актуальная реализация указана отдельно.

## Основа и базовый сервер

| Задача | Результат | Подтверждение |
| --- | --- | --- |
| Инфраструктура команд, фабрик и адаптеров | Движок создаёт предметы, строит команды по ключам и использует интерфейсы возможностей. Кодогенерация поддерживает регистрации из пакетов | [#1](https://github.com/stwz13/SpaceBattle/pull/1), [кодогенерация](../../SpaceBattle/SpaceBattle.Lib/Registration/RegisterIoCDependencyGeneratedStrategiesWithAdapters.cs) |
| Очереди, планировщик игр и управление потоками | Несколько партий обслуживаются набором серверных потоков. Квант ограничивает проход очереди одной игры. Топология поддерживает перераспределение | [#43](https://github.com/stwz13/SpaceBattle/pull/43), [GameRunner](../../SpaceBattle/SpaceBattle.Lib/Games/GameRunner.cs) |
| Размещение по кольцу и ограничение нагрузки | Стабильная маршрутизация по ID, виртуальные точки и измеритель занятости для подходящей конфигурации | [#38](https://github.com/stwz13/SpaceBattle/pull/38), [маршрутизация](02-runtime.md) |
| Разбор сообщений и объектная авторизация | JWT, белый список, дерево областей доступа, проверка полномочий до команды | [#43](https://github.com/stwz13/SpaceBattle/pull/43), [приказы](03-orders.md) |
| Снимки партий и всего сервера | Снимки содержат предметы и очередь. Расширения дополняют их своими разделами | [#43](https://github.com/stwz13/SpaceBattle/pull/43), [восстановление](06-persistence.md) |

## Игровой сценарий и доступ игроков

| Задача | Результат | Подтверждение |
| --- | --- | --- |
| Длительные действия и тики | Очередь сервера обслуживает повторяемые команды. В текущем составе поставщик тика и фаз выбирается пакетом | [#50](https://github.com/stwz13/SpaceBattle/pull/50), [#51](https://github.com/stwz13/SpaceBattle/pull/51), [#52](https://github.com/stwz13/SpaceBattle/pull/52), [бой](05-battle.md) |
| Согласование правил | Лобби с ревизиями и подтверждениями обоих участников | [#47](https://github.com/stwz13/SpaceBattle/pull/47), [GameRulesLobby](../../SpaceBattle/Plugins/GameLobbyPlugin/GameRulesLobby.cs) |
| Транзакционность макрокоманд | Журнал свойств, вставок и явно подключаемых компенсаций | [#55](https://github.com/stwz13/SpaceBattle/pull/55), [транзакции](../10-transactional-actions.md) |
| Программы и выдача токенов | Учетная запись получает JWT партии. Игрок загружает исходный код, сервер изолированно выполняет ход | [#53](https://github.com/stwz13/SpaceBattle/pull/53), [#56](https://github.com/stwz13/SpaceBattle/pull/56), [протокол](../10-player-programs.md) |
| Стартовые флоты, описания видов и заправщик | Стартовый состав проверяется по каталогу, сервер создаёт собственные ID. Вид, свойства и роли представлены независимыми контрактами | [#58](https://github.com/stwz13/SpaceBattle/pull/58), [#67](https://github.com/stwz13/SpaceBattle/pull/67), [#68](https://github.com/stwz13/SpaceBattle/pull/68), [каталог](../../SpaceBattle/Plugins/StartingFleetPlugin/StartingFleets.json) |
| Лимиты и завершение боя | Пакеты обеспечивают часы боя, предел жизни снаряда, итог и подготовку к выгрузке партии | [#59](https://github.com/stwz13/SpaceBattle/pull/59), [#60](https://github.com/stwz13/SpaceBattle/pull/60), [#73](https://github.com/stwz13/SpaceBattle/pull/73), [архив](06-persistence.md) |
| Обратная связь о приказах | Квитанции и состояние игры доступны по отдельным маршрутам | [#61](https://github.com/stwz13/SpaceBattle/pull/61), [HTTP](07-http-and-client.md) |
| Метеориты | Опциональный пакет с параметрами интервала, скорости и активного количества | [#62](https://github.com/stwz13/SpaceBattle/pull/62), [плагин](../../SpaceBattle/Plugins/MeteorsPlugin/MeteorsPlugin.cs) |
| Автоматические раунды двух программ | Загруженные программы фиксируются на бой, выполняются на сервере и проходят обычный путь приказа. В итоговой архитектуре режим подключается через отдельный HTTP-модуль и именованный игровой пакет | [#99](https://github.com/stwz13/SpaceBattle/pull/99), [#98](https://github.com/stwz13/SpaceBattle/pull/98), [тест](../../SpaceBattle/SpaceBattle.Tests/Tests/StartingFleetHttpTests.AutomaticPrograms.cs) |

## Расширяемость и эксплуатация

| Задача | Результат | Подтверждение |
| --- | --- | --- |
| HTTP-перенос активной партии | Партия передаётся между серверами через снимок, подготовку, подтверждение и буфер сообщений | [#57](https://github.com/stwz13/SpaceBattle/pull/57), [перенос](06-persistence.md) |
| Сборка расширений и состояние модулей | Оформлены регистрации расширений, жизненный цикл правил и независимые секции снимка | [#63](https://github.com/stwz13/SpaceBattle/pull/63), [#65](https://github.com/stwz13/SpaceBattle/pull/65), [#69](https://github.com/stwz13/SpaceBattle/pull/69), [#74](https://github.com/stwz13/SpaceBattle/pull/74) |
| Политики ошибок, проекции и форматы | Именованные реакции, расширяемое чтение состояния и фасад разбора документов | [#70](https://github.com/stwz13/SpaceBattle/pull/70), [#71](https://github.com/stwz13/SpaceBattle/pull/71), [#72](https://github.com/stwz13/SpaceBattle/pull/72) |
| Инверсия зависимостей и разделение хоста | Уровни композиции и публичные точки подключения дают заменять фабрики и кодеки. Сборка ядра отделена от выбранного боевого состава | [#75](https://github.com/stwz13/SpaceBattle/pull/75), [#76](https://github.com/stwz13/SpaceBattle/pull/76), [#90](https://github.com/stwz13/SpaceBattle/pull/90), [#91](https://github.com/stwz13/SpaceBattle/pull/91) |
| Вынос веб-интерфейса | Серверный репозиторий предоставляет нейтральное HTTP API. Отменённые встроенные веб-изменения относятся к истории | [Удаление серверной части веб-стека](https://github.com/stwz13/SpaceBattle/commit/6e9a20c), [границы проекта](01-system.md) |
| Библиотека и горячие расширения | Версионированное опубликованное DLL, выбор пакетов участниками, совместимое расширение работающей партии | [#46](https://github.com/stwz13/SpaceBattle/pull/46), [#93](https://github.com/stwz13/SpaceBattle/pull/93), [#95](https://github.com/stwz13/SpaceBattle/pull/95), [расширения](04-rules.md) |
| Траектории и поиск столкновений | Сменный вариант пути за тик и индекс кандидатов на базе двух пространственных сеток | [#66](https://github.com/stwz13/SpaceBattle/pull/66), [#94](https://github.com/stwz13/SpaceBattle/pull/94), [#97](https://github.com/stwz13/SpaceBattle/pull/97), [индекс](../../SpaceBattle/Plugins/CollisionPlugin/CollisionCandidateIndex.cs) |
| Механики боя в отдельных DLL | Пресет выбирает состав боя. Валидатор проверяет зависимости, контракты макрокоманд и поставщиков. Тестовый шахматный пакет проверяет границу с ядром | [#98](https://github.com/stwz13/SpaceBattle/pull/98), [тесты DLL](../../SpaceBattle/SpaceBattle.PluginTests/PluginComposedBattleHttpTests.cs) |
| Покрытие ветвей и интеграция тестовых проектов | Добавлены проверки путей обработки. CI объединяет покрытие ядра и плагинов | [#54](https://github.com/stwz13/SpaceBattle/pull/54), [#92](https://github.com/stwz13/SpaceBattle/pull/92), [#98](https://github.com/stwz13/SpaceBattle/pull/98), [CI](../../.github/workflows/ci.yml) |
| Операторский перенос и остановка | Нейтральный API списка и переноса партий, отдельные маршруты мягкой и жёсткой остановки | [#99](https://github.com/stwz13/SpaceBattle/pull/99), [#100](https://github.com/stwz13/SpaceBattle/pull/100), [операционные маршруты](07-http-and-client.md) |

## Границы выполненного

Подтверждённый пользовательский сценарий начинается с двух известных участников и согласованной партии. Автоматический подбор противников по истории, отказ от участия в будущих автоматических боях, рейтинг и таблица лидеров остаются требованиями без соответствующего сквозного сценария в этой ревизии. Архив боя даёт результат по конкретному ID и может стать источником данных для таких функций. Изоляция среды исполнения и сеть двух устройств требуют настройки конкретного окружения. Проверки плагинов и переносов описывают то, что тестируется в репозитории. [Ранние этапы проекта](../08-history.md) · [Проверки](08-playbook.md)
