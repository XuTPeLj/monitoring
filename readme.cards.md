# Карточки команд

Команды выполняются из корня репозитория, рядом с этим файлом.

## 1. Как запускать

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
.\src\CommandCards\bin\Debug\net8.0\CommandCards.exe
```

## 2. Как билдить

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/CommandCards/CommandCards.csproj
```

Готовый файл: `src/CommandCards/bin/Debug/net8.0/CommandCards.exe`

## Куда сохраняются настройки

```text
D:\1\monitoring\monitoring\src\CommandCards\cards\03-процессы.json
```

Папка: `src/CommandCards/cards`. Один файл JSON — одна карточка. Порядок на экране — по имени файла. Если карточки не помещаются в строку, они переносятся на следующую, окно прокручивается вниз.

## Подробности

Программа читает папку настроек. В файле название, команда PowerShell, интервал в секундах, таймаут, единица измерения и способ вывода.

Пример:

```json
{
  "title": "Процессы",
  "command": "(Get-Process).Count",
  "intervalSeconds": 15,
  "timeoutSeconds": 20,
  "display": "chart",
  "unit": "шт."
}
```

`display`: `lastValue` — последнее значение, `list` — весь список, `chart` — график. Старые `number`, `lastLine` и `status` читаются как последнее значение, `text` и `lines` — как весь список. Для числа единица берётся из `unit`. Если поле пустое, а команда сама напечатала `%`, подпись берётся из вывода. `303 шт.` на карточке «Процессы» — количество процессов, не проценты. В режиме графика каждое новое число добавляется на линию, на карточке остаётся последнее значение и последние 60 точек.

Кнопки — иконки, описание появляется при наведении. На карточке: выполнить один раз, автообновление по своему интервалу, настроить. Общая кнопка «Автообновление всех карточек» включает повтор у каждой. «Остановить все карточки» выключает его и прерывает текущие команды. «Новая карточка» создаёт JSON, «Перечитать папку настроек» подхватывает файлы с диска.

Сборка Release:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" build src/CommandCards/CommandCards.csproj -c Release
```

Готовый файл: `src/CommandCards/bin/Release/net8.0/CommandCards.exe`

`dotnet` не в PATH: SDK лежит в `%USERPROFILE%\.dotnet`. Без `DOTNET_ROOT` exe пишет `You must install .NET`.

Кнопка папки справа от пути выбирает эту папку или другую рядом. Выбор запоминается. Переменная `COMMANDCARDS_DIR` важнее запомненного пути. Если её нет и папка ещё не выбиралась, файлы лежат в `src/CommandCards/cards`, а без `CommandCards.csproj` — в `%LocalAppData%\CommandCards\cards`.

Тесты:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" test tests/CommandCards.Tests/CommandCards.Tests.csproj
```
