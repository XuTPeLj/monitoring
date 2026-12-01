# TopReport

Команды выполняются из корня репозитория, рядом с этим файлом.

## 1. Как запускать

```powershell
dotnet run --project src/TopReport/TopReport.csproj
```

Программа снимает `top`, сохраняет файл и сразу открывает историю. Стрелки листают снимки, `g` переходит к номеру, `t` — ко времени, `q` закрывает программу.

## 2. Как билдить

```powershell
dotnet build src/TopReport/TopReport.csproj
```

```text
src/TopReport/bin/Debug/net8.0/TopReport.exe
```

## Куда сохраняется история

```text
D:\1\monitoring\monitoring\src\TopReport\history\20261201-140822-321.txt
```

Папка: `src/TopReport/history`. Имя файла — время снимка, `yyyyMMdd-HHmmss-fff.txt`.

## Подробности

Запуск без аргументов выполняет `top -b -n 1 -w 200` и открывает последний снимок. Клавиши внутри программы: `←` `→` соседние снимки, `Ctrl+Home` `Ctrl+End` первый и последний, `g` номер, `t` время, `↑` `↓` `PgUp` `PgDn` `Home` `End` текст, `q` или `Esc` выход.

Сборка Release:

```powershell
dotnet build src/TopReport/TopReport.csproj -c Release
```

```text
src/TopReport/bin/Release/net8.0/TopReport.exe
```

Прямой запуск exe требует установленный runtime .NET 8. Если файл пишет `You must install .NET`, запускайте через `dotnet run`.

Если PowerShell не находит `dotnet`, SDK из профиля пользователя:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" --version
```

На Windows без `top` в `PATH` программа вызывает `wsl.exe --cd / -e top`. В WSL нужен пакет `procps`.

Другая папка истории задаётся переменной `TOPREPORT_HISTORY`. Если рядом с программой нет `TopReport.csproj` и переменная не задана, файлы пишутся в `%LocalAppData%\TopReport\history`.

Тесты:

```powershell
dotnet test tests/TopReport.Tests/TopReport.Tests.csproj
```
