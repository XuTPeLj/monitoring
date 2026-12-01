# Мониторинг

Решение на .NET 8 для Windows. В нём четыре отдельные программы:

| Проект | Что делает |
| --- | --- |
| `src/MonitoringWidget` | Окно дежурного: серверы, показатели, график, настройки, трей. Сейчас данные демонстрационные. |
| `src/TopReport` | Окно со снимками `top`: история слева, текст выбранной точки справа. |
| `src/ChartBoilerplate` | Окно с графиком: раз в секунду добавляется новое значение. |
| `src/CommandCards` | Окно карточек: каждая читает свой JSON из папки настроек, выполняет команду и показывает результат. |

Тесты лежат в `tests/` — по проекту на каждую программу.

## Что нужно

- Windows 10 или новее.
- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0), в том числе поддержка Windows Desktop (она входит в SDK).
- Для `TopReport` ещё нужен WSL с командой `top` (`procps`).

SDK лежит в профиле пользователя. Команды ниже вызывают его так:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" --version
```

Команды ниже запускаются из корня репозитория, там где лежит `Monitoring.slnx`.

## Собрать

Виджет, `TopReport` и карточки собираются так:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/MonitoringWidget/MonitoringWidget.csproj
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/TopReport/TopReport.csproj
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/CommandCards/CommandCards.csproj
```

Готовые файлы:

- `src/MonitoringWidget/bin/Debug/net8.0-windows/MonitoringWidget.exe`
- `src/TopReport/bin/Debug/net8.0/TopReport.exe`
- `src/CommandCards/bin/Debug/net8.0/CommandCards.exe`

Эти exe рассчитаны на установленный runtime. Запускайте их командами из разделов ниже.

График собирается вместе с runtime, отдельно .NET на машине не нужен. Сборка для запуска двойным щелчком:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish src/ChartBoilerplate/ChartBoilerplate.csproj -c Release
```

Exe лежит здесь:

```text
src/ChartBoilerplate/bin/Release/net8.0-windows/win-x64/publish/ChartBoilerplate.exe
```

Папка `publish` большая: рядом с exe лежит весь runtime. Переносить программу нужно папкой целиком.

## Запускать

### Виджет мониторинга

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project src/MonitoringWidget/MonitoringWidget.csproj
```

Окно встаёт у правого края экрана. Крестик прячет его в трей, выход — пункт «Выход» у иконки. Настройки пишутся в `%LocalAppData%\MonitoringWidget\settings.json`. Подзаголовок «демо» значит, что цифры генерируются локально и по адресу API не ходят.

### Вывод top

Окно «Результаты top»:

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
.\src\TopReport\bin\Debug\net8.0\TopReport.exe
```

Команда лежит рядом с exe в `command.ps1`. Сборка этот файл не меняет, он меняется только если его правите вы. История: `src/TopReport/history`. Подробности в `readme.top.md`.

### Карточки команд

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
.\src\CommandCards\bin\Debug\net8.0\CommandCards.exe
```

Папка настроек: `src/CommandCards/cards`. Один файл JSON — одна карточка. Порядок на экране — по имени файла. Если карточки не помещаются в строку, они переносятся на следующую, окно прокручивается вниз.

В файле название, команда PowerShell, интервал в секундах, таймаут, единица измерения и способ вывода: текст, последняя строка, число, список строк или код выхода. Кнопки — иконки, описание появляется при наведении. На карточке: выполнить один раз, автообновление по своему интервалу, настроить. Общая кнопка «Автообновление всех карточек» включает повтор у каждой. «Остановить все карточки» выключает его и прерывает текущие команды.

Другая папка задаётся переменной `COMMANDCARDS_DIR`. Если рядом с программой нет `CommandCards.csproj` и переменная не задана, файлы лежат в `%LocalAppData%\CommandCards\cards`.

### График

Из SDK, без предварительной публикации:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project src/ChartBoilerplate/ChartBoilerplate.csproj
```

Либо двойной щелчок по exe из папки `publish` после команды `publish` выше. Окно называется «График значения». Новое число появляется каждую секунду, на графике остаётся последняя минута.

## Тесты

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" test tests/MonitoringWidget.Tests/MonitoringWidget.Tests.csproj
& "$env:USERPROFILE\.dotnet\dotnet.exe" test tests/TopReport.Tests/TopReport.Tests.csproj
& "$env:USERPROFILE\.dotnet\dotnet.exe" test tests/ChartBoilerplate.Tests/ChartBoilerplate.Tests.csproj
& "$env:USERPROFILE\.dotnet\dotnet.exe" test tests/CommandCards.Tests/CommandCards.Tests.csproj
```

Тесты не открывают трей и не вызывают настоящий `top`. Тесты карточек запускают короткий PowerShell.
