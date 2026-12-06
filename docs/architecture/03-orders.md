# 3. Приказы, авторизация и обработка ошибок

## Кто предъявляет полномочия

`POST /auth/player-token` принимает `login`, `password` и `game`. Хост проверяет данные учётной записи и допуск к партии, затем выдаёт короткоживущий JWT. Ответ содержит `accessToken`, `tokenType` и `expiresIn`, а HTTP-заголовок `Cache-Control: no-store` просит промежуточные системы не кэшировать ответ. Другие запросы используют `Authorization: Bearer <JWT>`. Валидатор проверяет подпись и ограничения токена. Идентичность игрока берётся из подтверждённых утверждений JWT. Идентификатор партии в теле или URL сверяется с токеном в операциях, которые его требуют. [Выдача JWT по HTTP](../../SpaceBattle/SpaceBattle.Http/PlayerTokens/PlayerTokenEndpoints.cs) · [Реализация издателя](../../SpaceBattle/SpaceBattle.Lib/Authentication/JwtPlayerTokenIssuer.cs)

На чистом сервере штатные `PlayerTokenIssuance:Accounts` и `GamesByPlayer` пусты. Локальный сценарий клиента создаёт временные учётные записи и допуски. Имея токен игры, пользователь получает право обращаться к её маршрутам, а возможность двигать конкретный объект сервер проверяет через дерево доступа. У приложения есть отдельные полномочия для публикации пакетов, операторского переноса и запросов между серверами. [Конфигурация](../../SpaceBattle/SpaceBattle.Http/appsettings.json) · [Запуск стенда](08-playbook.md)

## Как приказ становится командой

```mermaid
sequenceDiagram
    participant Origin as HTTP или программа
    participant Receiver as Приёмник
    participant Host as Хост партии
    participant Rules as Разбор и авторизация
    participant Action as Игровое действие
    Origin->>Receiver: gameId, command, args и идентичность
    Receiver->>Receiver: Проверка входа и белого списка
    Receiver->>Host: Поставить работу в очередь
    Host->>Rules: Обработка в области партии
    Rules->>Rules: Проверить действие и права на роли
    Rules->>Action: Выполнить собранную команду
    Action-->>Host: Итог исполнения
```

Типовое содержимое конверта для разрешённого канала сообщений выглядит так.

```json
{
  "gameId": "duel",
  "command": "FleetOrder",
  "args": {
    "id": "fleet-1-1",
    "action": "Rotation"
  }
}
```

Приёмник разбирает сообщение, проверяет имя по `AllowedCommands` и направляет работу к нужной партии. `IoCMessageInterpreter` разрешает ключ `Messages.Command.<имя>` с самим сообщением. `FleetOrderCommand` извлекает `id`, `action` и словарь `roles`. Фабрика проверяет правило доступности действия, требуемые роли и права, после чего собирает действие. Канал программ формирует такой конверт из результата бота и проверенной идентичности. В автоматическом бою инициатором игровых приказов служит программа. [HTTP-приём](../../SpaceBattle/SpaceBattle.Http/ApiEndpoints.cs) · [MessageReceiver](../../SpaceBattle/SpaceBattle.Lib/Receivers/MessageReceiver.cs) · [IoCMessageInterpreter](../../SpaceBattle/SpaceBattle.Lib/Messages/IoCMessageInterpreter.cs) · [FleetOrderCommand](../../SpaceBattle/SpaceBattle.Lib/Commands/FleetOrderCommand.cs) · [FleetOrderActionFactory](../../SpaceBattle/SpaceBattle.Lib/Factories/FleetOrderActionFactory.cs)

## Дерево и роли

Дерево описывает области доступа. `InheritedGrantRule` учитывает разрешения, выданные в предках области объекта. При создании флотов сервер создаёт привязки участников и определяет область каждого объекта флотилии. Благодаря этому выдача права на уровень флотилии охватывает её объекты. `ReadShipState` используется для данных программы игрока. Разрешение на действие проверяется там, где известен предмет и его роль. Для заправки, например, идентификатор в `id` относится к источнику топлива, а `roles.Target` указывает объект-получатель. Каждая роль проверяется отдельно. [AccessAreaTree](../../SpaceBattle/SpaceBattle.Lib/Authorization/AccessAreaTree.cs) · [InheritedGrantRule](../../SpaceBattle/SpaceBattle.Lib/Authorization/InheritedGrantRule.cs) · [Области объектов флотилии](../../SpaceBattle/SpaceBattle.Lib/Authorization/FleetObjectAccessAreas.cs) · [Регистрация доступа флотов](../../SpaceBattle/SpaceBattle.Lib/Registration/RegisterIoCDependencyFleetAccess.cs)

## Что означает подтверждение приёма

| Сигнал | Когда появляется |
| --- | --- |
| `202 Accepted` | Запрос принят в обработку. При регистрации квитанции ответ содержит `orderId` и `Location` |
| `Queued` / `Running` | Квитанция создана / начато исполнение |
| `Executed` | Команда завершилась успешно |
| `Rejected` | При обработке обнаружено нарушение правил вызова или полномочий |
| `Failed` | Исполнение завершилось с ошибкой |
| `404` при чтении квитанции | Квитанция недоступна с этой идентичностью, уже вышла из хранения или отсутствует |
| `503` с `Retry-After: 1` | Общий обработчик обнаружил переполнение сервера |

Успех команды и результат боя отвечают на разные вопросы. Даже `Executed` у выстрела означает успешное создание действия, а попадание и победа определяются позже симуляцией. Книга квитанций ограничена настройками ёмкости и времени хранения. В штатной конфигурации это 4096 записей и 30 минут. При повторном сетевом запросе нельзя выводить дедупликацию из одного `202`. [Квитанции HTTP](../../SpaceBattle/SpaceBattle.Http/OrderFeedbackEndpoints.cs) · [Статусы](../../SpaceBattle/SpaceBattle.Lib/Runtime/OrderExecutionStatus.cs) · [Хранение](../../SpaceBattle/SpaceBattle.Lib/Runtime/OrderReceiptBook.cs) · [Отображение ошибок HTTP](../../SpaceBattle/SpaceBattle.Http/GameRequestDispatch.cs)

## Композиция и транзакция

Макрокоманда собирает последовательность шагов. Движение с расходом топлива естественно разделено на проверку достаточности, перемещение и списание. При включённых `Transactions:Enabled` у хоста и `Transactions.Enabled` у партии композиции `Commands.Action` и `Commands.ContextAction` получают транзакционные декораторы. Сгенерированные сеттеры записывают предыдущее значение. Вставка через обёрнутое хранилище журналирует добавленный экземпляр. Для внешних эффектов предусмотрен `ITransactionCommandEffect` и журнал `ITransactionUndo`. При ошибке изменения отменяются в обратном порядке. Вложенное действие имеет точку отката в общем журнале. [Транзакционные действия](../10-transactional-actions.md) · [Граница отката](../../SpaceBattle/SpaceBattle.Lib/Interfaces/ITransactionUndo.cs)

Свойство, которое требуется восстановить, должно существовать до записи. Для изменений по ссылке, прямых записей в объект и внешнего ввода-вывода нужен явно спроектированный откат. Штатный обработчик получает исходную ошибку после успешной компенсации. Сбой самой компенсации создаёт `TransactionRollbackException` и приводит к остановке затронутой игры по соответствующей политике. Для теста полезно намеренно закончить шаг ошибкой после вставки объекта и проверить значения всех уже изменённых свойств. [Запись свойств в транзакции](../../SpaceBattle/SpaceBattle.Lib/Registration/TransactionalPropertyWrites.cs) · [Область транзакции](../../SpaceBattle/SpaceBattle.Lib/Registration/ActionTransactionScope.cs)

## Кто решает, что делать при исключении

Ошибки синхронного HTTP-запроса обрабатываются на его границе. Для ошибок после постановки команды работают политика исполнения и зарегистрированные реакции. Штатно есть реакции повторения, пропуска и остановки, включая остановку игры или потока в подходящем контексте. Именованная реакция добавляется собственной реализацией `INamedErrorAction`. При настройке повторов важно понимать, какие изменения уже отменены и безопасно ли выполнить эту же команду ещё раз. Тики и длительные операции имеют собственные точки отчётности и применения политики. [Именованные реакции и конфигурация](../17-named-error-actions.md) · [Контракт реакции](../../SpaceBattle/SpaceBattle.Lib/Interfaces/INamedErrorAction.cs) · [Обработка в хосте игры](../../SpaceBattle/SpaceBattle.Lib/Runtime/ManagedGameHost.Errors.cs)
