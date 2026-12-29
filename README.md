# SpaceBattle

[`Server/`](Server) содержит переиспользуемое серверное ядро, хосты, SDK и тесты платформы. [`SpaceBattle/`](SpaceBattle) содержит игру, её HTTP-интеграцию, механики и игровые тесты. Игровые проекты используют контракты и инфраструктуру ядра.

Выполните команды ниже из корня репозитория с .NET SDK 10.

```sh
dotnet test Server/Server.slnx -c Release
dotnet test SpaceBattle.slnx -c Release
```

Первая команда проверяет только серверную платформу. Вторая проверяет всё решение. Для полной сборки также нужен Python 3 для генерации каталога коллизий.

[UniversalHost demo](docs/demo.md) - `python scripts/demo.py`

[Локальная дуэль, запись боя и дашборд](docs/20-local-game-host.md)

## Документация

- [Архитектура и руководство по запуску](docs/architecture/README.md)
- [Универсальная платформа и устройство ядра](docs/architecture/12-platform.md)
- [Применяемые архитектурные паттерны и SOLID](docs/architecture/13-patterns.md)
- [Подключение плагинов к ядру — практическая инструкция](docs/architecture/14-plugin-guide.md)
- [Выполненные задачи](docs/architecture/09-completed-work.md)
