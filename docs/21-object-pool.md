# Пул игровых объектов

Серверный плагин `ObjectPoolHost` использует свободные экземпляры `GameItem` и их словари свойств повторно. В каждой партии свой пул для всех видов объектов. Типичный случай — новый выстрел после того, как предыдущий снаряд покинул хранилище.

## Подключение

Соберите модуль из корня репозитория и передайте путь к DLL тому же процессу, который запускает HTTP-сервер.

```powershell
dotnet build SpaceBattle/Plugins/ObjectPoolHost/ObjectPoolHost.csproj -c Release
$env:Server__HostPlugins__ObjectPool = (Resolve-Path SpaceBattle/Plugins/ObjectPoolHost/bin/Release/net10.0/ObjectPoolHost.dll).Path
$env:Server__ObjectPool__MaximumRetained = '64'
```

Запустите сервер с обычными настройками. Для отключения уберите запись из `Server:HostPlugins` и перезапустите процесс. В правилах лобби выбирать пакет не требуется.

`Server:ObjectPool:MaximumRetained` задаёт максимальное число свободных экземпляров на партию. По умолчанию оно равно 64. Значение меньше единицы отклоняется при запуске. При пустом пуле фабрика создаёт экземпляр, поэтому число одновременно активных объектов может превышать лимит.

## Жизненный цикл

1. [ObjectPoolHostModule](../SpaceBattle/Plugins/ObjectPoolHost/ObjectPoolHostModule.cs) подключает серверное расширение. Оно использует существующие регистрации `Factories.GameItem` и фабрики контекста боя. При одновременной установке других расширений с `UseGameItemFactory` или `UseBattleContextFactory` действует последняя регистрация каждой фабрики.
2. При вызове `IGameItemFactory.Create` в скоупе игры [ObjectPoolExtension](../SpaceBattle/Plugins/ObjectPoolHost/ObjectPoolExtension.cs) находит пул по экземпляру хранилища. Новый контекст при восстановлении получает отдельный пул. Вне партии действует обычная фабрика.
3. [GameItemPool](../SpaceBattle/Plugins/ObjectPoolHost/GameItemPool.cs) заполняет объект переданными свойствами и выдаёт отдельную ссылку `IGameItem` на срок его жизни. При ошибке заполнения фабрика возвращает экземпляр и пробрасывает исключение.
4. После успешного `Remove` [декоратор хранилища](../SpaceBattle/Plugins/ObjectPoolHost/ReturningGameItemStorage.cs) сохраняет пары свойств для старых ссылок, очищает словарь и возвращает ресурс ровно один раз. Так же работает отмена вставки при откате команды. Старая ссылка допускает чтение и запись независимо от следующей выдачи. Копирование свойств поверхностное. Значения сохраняют обычную семантику ссылок игры.
5. Если вызывающий код создал объект и не передал его хранилищу, объект доступен сборщику мусора после потери последней ссылки. В снимок попадают только данные объектов партии. Служебное состояние пула не сериализуется.

## Подстановка стратегии

Для другой политики хранения зарегистрируйте реализацию `ObjectPoolProvider` в DI серверного модуля с ключом `typeof(GameItemPool)`. Провайдер должен создавать отдельный пул на каждый вызов `Create`, использовать переданную политику очистки и исключать одновременную выдачу одного экземпляра. Пример со счётчиками находится в [TrackingPoolProvider](../SpaceBattle/SpaceBattle.Tests/Tests/TrackingPoolProvider.cs).

```csharp
services.AddKeyedSingleton<ObjectPoolProvider>(typeof(GameItemPool), provider);
```

[Тесты фабрики и хранилища](../SpaceBattle/SpaceBattle.Tests/Tests/GameItemPoolTests.cs) проверяют общий контракт. [Проверка через сервер](../SpaceBattle/SpaceBattle.Tests/Tests/BattleResultHttpTests.ObjectPool.cs) запускает модуль через `Server:HostPlugins`, выполняет выстрелы и тики, проверяет откат, изоляцию и чтение снимка без плагина.
