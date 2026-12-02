# Наблюдение за боем и квитанции

`Server:OrderReceipts` задаёт число квитанций и время их хранения. Штатные реализации `IHttpMessageSubmission` и `IHttpProgramOrderSubmission` возвращают `202 Accepted` с `orderId` для принятого приказа. Игрок проверяет исполнение через `GET /games/{id}/orders/{orderId}`. Квитанция доступна только автору приказа.

`GET /games/{id}/state` показывает объекты и итог боя. Для запроса требуется JWT текущей партии. После архивирования API возвращает итог и пустой список объектов.

`RegisterIoCDependencyOrderReceipts` использует штатный приёмник и политику ошибок. Ключ `Messages.Orders.Receipts` возвращает `Func<IOrderReceiptBook?>` в скоупе сервера. `Battle.Observation.Project` возвращает наблюдаемое состояние в скоупе партии. Обе регистрации принимают ноль аргументов.
