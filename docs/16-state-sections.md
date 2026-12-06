# Проекции состояния, результата и хода

`GET /games/{id}/state` и `GET /games/{id}/result` получают JSON от активного пакета партии. Перед чтением HTTP-хост проверяет токен и идентификатор партии. Проекция выполняется на потоке этой партии, получает `PlayerIdentity` и сама определяет видимые данные. Если проекция вернула `null`, HTTP-запрос получает `404`. При отсутствии поставщика хост может обратиться к дополнительно подключённому архиву через `IHttpGameProjectionFallback`.

Игровой модуль регистрирует типизированный делегат через `RegisterService` с одним из ключей `GameProjections.State`, `GameProjections.Result` или `GameProjections.ProgramTurn`. Сервер проверяет, что пакет не претендует на ключ, уже занятый в партии. Модуль может предоставлять только нужные ему проекции.

```csharp
registration.RegisterService(GameProjections.State, services => viewer =>
    services.Resolve<Board>(BoardService.Key).Project(viewer.PlayerId));
```

Значение `GameProjections.ProgramTurn` добавляет поля в JSON, который получает программа игрока. Служебные `gameId` и `playerId` добавляет сервер из аутентифицированного запроса. Для боя плагин публикует поле `ships`. Шахматный плагин может добавить `board`. Снимки по-прежнему используют отдельный `RegisterSnapshotSection`.
