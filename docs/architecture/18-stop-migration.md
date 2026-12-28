# Перенос управления потоками

Пакеты, использующие HardStopCommand, SoftStopCommand, StopThreadCommand, IThreadStopControl, IThreadStopStrategy или встроенные стратегии, должны импортировать Platform.Runtime и пересобраться. Изменено полное имя типа. ThreadStopControl остаётся внутренним. WorkerHost использует те же команды, что и нагрузочный стенд. Проверка потока выполняется перед применением стратегии. Дополнительная стратегия передаётся в StopThreadCommand.

Поиск по исходникам и конфигурации показал, что RegisterIoCDependencyRouting, RegisterIoCDependencyThreadStop и RebalanceDependencies нужны тестовым стендам. Они перенесены в SpaceBattle.Tests. Вместо тестового кольца игра получает маршрут через SharedWorkerExtension. Внешним пакетам нельзя полагаться на тестовые регистрации. Для изменения топологии используйте операторский контракт хоста.

RuntimeForwarders сохранены для загрузки ранее собранных потребителей с именами Platform.Runtime. Отсутствие ссылок в текущих исходниках не доказывает отсутствие двоичных потребителей.
