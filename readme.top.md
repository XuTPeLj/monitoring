# TopReport

Команды выполняются из корня репозитория, рядом с этим файлом.

## 1. Как запускать

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
.\src\TopReport\bin\Debug\net8.0\TopReport.exe
```

## 2. Как билдить

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/TopReport/TopReport.csproj
```

Готовый файл: `src/TopReport/bin/Debug/net8.0/TopReport.exe`

## Куда сохраняется история

```text
D:\1\monitoring\monitoring\src\TopReport\history\20261201-140822-321.txt
```

Папка: `src/TopReport/history`. Имя файла — время снимка, `yyyyMMdd-HHmmss-fff.txt`.

## Подробности

Программа читает команду из файла рядом с exe, выполняет её, сохраняет вывод и сразу открывает историю.

Файл команды: `src/TopReport/bin/Debug/net8.0/command.ps1`. Сборка его не меняет. Он меняется только если правите его сами. Поменяйте скрипт и запустите программу снова.

Команда одного снимка:

```text
top -b -n 1 -w 200
```

Пример SSH:

```text
ssh root@5.75.204.240 "top -b -n 1 -w 200"
```

В заголовке окна перечислены команды из `command.ps1`. У той, которая выполняется, в начале стоит «Выполняется:». Открывается окно «Результаты top». «Запустить один раз» выполняет `command.ps1` и пишет снимок в историю. «Запустить автообновление» повторяет команду с заданным интервалом и добавляет каждый снимок в список слева. «Остановить автообновление» останавливает повтор. «Найти в истории» переходит по номеру или времени. Сверху самый большой номер, внизу — 1. «Очистить» удаляет файлы снимков, список слева становится короче. Слева список снимков, справа таблица. Галочки «Колонки» скрывают поля, «Подсветить» выделяет выбранную колонку жирным. Зелёная строка — процесс в состоянии R, жёлтая — %CPU от 1, красная — Z. `←` и `→` переключают соседние снимки, когда курсор не в поле поиска.

`command.ps1` выполняется через PowerShell. Строки с `#` — комментарии.

Сборка Release:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/TopReport/TopReport.csproj -c Release
```

Готовый файл: `src/TopReport/bin/Release/net8.0/TopReport.exe`

`dotnet` не в PATH: SDK лежит в `%USERPROFILE%\.dotnet`. Без `DOTNET_ROOT` exe пишет `You must install .NET`.

В новом `command.ps1` уже записано `wsl.exe --cd / -e top -b -n 1 -w 200`. В дистрибутиве WSL нужен пакет `procps`.

Другая папка истории задаётся переменной `TOPREPORT_HISTORY`. Если рядом с программой нет `TopReport.csproj` и переменная не задана, файлы пишутся в `%LocalAppData%\TopReport\history`.

Тесты:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" test tests/TopReport.Tests/TopReport.Tests.csproj
```
