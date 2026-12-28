# Миграция игровых пакетов после #249

SpaceBattleApplication реализует IApplicationInstance. Она открывает игровую сессию через WorkerAccess и не владеет пулом. BattleApplication предоставляет игровой API сессии. За физические потоки отвечает WorkerHost платформы.

Для перехода пересоберите пакеты. Замените SpaceBattleServer на SpaceBattleApplication, ServerComposition на BattleComposition, ServerApplication и IServerApplication на BattleApplication и IBattleApplication. В настройках и расширениях замените префикс Server на Battle у Options, OptionsBuilder, ExtensionRegistration и соответствующих интерфейсов IServerOptionsContributor, IServerModuleSettings, IServerExtension и IServerSnapshots.

Имена разделов конфигурации Server и строковые ключи IoC сохранены. Обработчик ошибок приложения доступен по ErrorDependencies.ExecutionHandler. Ключи создания и остановки физических потоков используются только тестовым стендом. IServerSession описывает общий контракт хоста и остаётся частью платформы.

## Автономные стенды и команды

В рабочей сборке SpaceBattle.Http присутствует только чтение параметров BattleSetup и подключение действующей сессии. Автономные стенды используют FixtureComposition и ServerLifetime из PluginFixtures/HttpFixture. API HttpApplication.Build заменён на HttpApplication.Map для уже собранного приложения. HostComposition.Configure принимает явный делегат регистрации привязки сессии. Код прикладного плагина должен запрашивать IBattleApplication после открытия адаптера.

Вместо прямого создания StartServerCommand, SoftStopServerCommand и HardStopServerCommand используйте существующие ключи ServerDependencies.Start, SoftStop и HardStop. Они возвращают CallbackCommand для соответствующего IExecutionLifetime. Для ожидания завершения используйте непосредственно асинхронные методы контракта.
