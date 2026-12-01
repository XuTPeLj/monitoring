# Мониторинг

Решение на .NET 8 для Windows. В нём три отдельные программы:

| Проект | Что делает |
| --- | --- |
| `src/MonitoringWidget` | Окно дежурного: серверы, показатели, график, настройки, трей. Сейчас данные демонстрационные. |
| `src/TopReport` | Снимает вывод команды `top`, сохраняет историю и позволяет открыть любую точку. |
| `src/ChartBoilerplate` | Окно с графиком: раз в секунду добавляется новое значение. |

Тесты лежат в `tests/` — по проекту на каждую программу.

## Что нужно

- Windows 10 или новее.
- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0), в том числе поддержка Windows Desktop (она входит в SDK).
- Для `TopReport` ещё нужен WSL с командой `top` (`procps`).

Проверьте, что SDK виден в терминале:

```powershell
dotnet --version
```

Если PowerShell пишет, что `dotnet` не найден, а SDK ставился в профиль пользователя, вызывайте его по полному пути. Дальше в командах вместо `dotnet` подставляйте этот путь:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" --version
```

Команды ниже запускаются из корня репозитория, там где лежит `Monitoring.slnx`.

## Собрать

Виджет и `TopReport` собираются так:

```powershell
dotnet build src/MonitoringWidget/MonitoringWidget.csproj
dotnet build src/TopReport/TopReport.csproj
```

Готовые файлы:

- `src/MonitoringWidget/bin/Debug/net8.0-windows/MonitoringWidget.exe`
- `src/TopReport/bin/Debug/net8.0/TopReport.exe`

Эти exe рассчитаны на установленный runtime. Надёжный способ запуска — `dotnet run` из разделов ниже.

График собирается вместе с runtime, отдельно .NET на машине не нужен. Сборка для запуска двойным щелчком:

```powershell
dotnet publish src/ChartBoilerplate/ChartBoilerplate.csproj -c Release
```

Exe лежит здесь:

```text
src/ChartBoilerplate/bin/Release/net8.0-windows/win-x64/publish/ChartBoilerplate.exe
```

Папка `publish` большая: рядом с exe лежит весь runtime. Переносить программу нужно папкой целиком.

## Запускать

### Виджет мониторинга

```powershell
dotnet run --project src/MonitoringWidget/MonitoringWidget.csproj
```

Окно встаёт у правого края экрана. Крестик прячет его в трей, выход — пункт «Выход» у иконки. Настройки пишутся в `%LocalAppData%\MonitoringWidget\settings.json`. Подзаголовок «демо» значит, что цифры генерируются локально и по адресу API не ходят.

### Вывод top

Один снимок в консоль и в файл истории:

```powershell
dotnet run --project src/TopReport/TopReport.csproj
```

Файлы истории: `src/TopReport/history`. Та же программа сразу открывает просмотр: стрелки листают снимки, `g` переходит к номеру, `t` — ко времени, `q` закрывает окно. Подробности в `readme.top.md`.

### График

Из SDK, без предварительной публикации:

```powershell
dotnet run --project src/ChartBoilerplate/ChartBoilerplate.csproj
```

Либо двойной щелчок по exe из папки `publish` после команды `dotnet publish` выше. Окно называется «График значения». Новое число появляется каждую секунду, на графике остаётся последняя минута.

## Тесты

```powershell
dotnet test tests/MonitoringWidget.Tests/MonitoringWidget.Tests.csproj
dotnet test tests/TopReport.Tests/TopReport.Tests.csproj
dotnet test tests/ChartBoilerplate.Tests/ChartBoilerplate.Tests.csproj
```

Тесты не открывают трей и не вызывают настоящий `top`.
