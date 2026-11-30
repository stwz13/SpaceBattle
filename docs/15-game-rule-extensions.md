# Внешние адаптеры и параметры игровых правил

Модуль подключает адаптеры в `IServiceCollection`. Штатная сборка сервера исполняет их команды регистрации в серверном IoC-скоупе после встроенных команд и до начала игры. Адаптер разрешается по существующему ключу `GeneratedNames.AdapterDependency(typeof(TView))` с одним `IGameItem`. Дубликаты интерфейсов и попытки занять уже зарегистрированный ключ приводят к ошибке запуска.

```csharp
services.AddGameRuleAdapter(RegisterIoCDependencyGameRuleAdapter.Generate<IMyReadableView>());
services.AddGameRuleAdapter(RegisterIoCDependencyGameRuleAdapter.Explicit<IMyActionView>(item => new MyActionAdapter(item)));
services.AddSingleton<IGameObjectRuleValue>(myConverter);
services.AddSingleton(new FleetContextOrder("MyAction", "Source", ["Target"]));
services.AddSingleton(myRuleCommandRegistration);
```

Для сгенерированного адаптера объявите публичный интерфейс со свойствами. Композиция передаст его в генератор и в схему `GameRules:ObjectSchema`. Чтобы привязать значение правила, добавьте в схему имя поля, полное имя интерфейса, имя свойства и имя преобразователя. Значение для `objects.<Вид>` применяется в IoC-скоупе согласованной игры. Для интерфейса с методами используется явный адаптер. Его стратегия создаётся из `IGameItem` и предоставляется фабрике команды через тот же ключ.

Имена дополнительных ролей задаются в `FleetContextOrder`. Фабрика шага получает `ICommandContext` и разрешает адаптеры участников по ролям. Авторизация проходит по действующему маршруту `FleetOrder`. При пропущенной или недоступной роли игровая команда не применяется.

Согласованные правила по-прежнему могут ссылаться на будущие имена шагов. Для исполнения шага нужна фабрика, зарегистрированная через `RegisterIoCDependencyRuleCommand`.
