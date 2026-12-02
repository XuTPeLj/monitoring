# log-follow.sh

Печатает только новые байты лога. Своих сообщений нет. Аргументов нет.

Файл: `src/CommandCards/examples/log-follow.sh`.

## Как запускать

Из PowerShell:

```powershell
& 'C:\Program Files\Git\bin\bash.exe' 'D:\1\monitoring\monitoring\src\CommandCards\examples\log-follow.sh'
```

Карточка «Лог» вызывает эту же команду. Вид вывода — «Дополнять строками». Поле `resultPath` — файл, куда сохраняется вывод. При включении автообновления карточка сразу показывает этот файл и дописывает в него новые строки. Путь полный или относительно файла карточки. Если репозиторий лежит не в `D:\1\monitoring\monitoring`, поправьте путь в команде карточки.

## Путь к настройке карточки

```text
D:\1\monitoring\monitoring\src\CommandCards\cards\04-лог.json
```

## Пример карточки

```json
{
  "title": "Лог",
  "command": "& 'C:\\Program Files\\Git\\bin\\bash.exe' 'D:\\1\\monitoring\\monitoring\\src\\CommandCards\\examples\\log-follow.sh'",
  "intervalSeconds": 5,
  "timeoutSeconds": 20,
  "display": "append",
  "unit": "",
  "width": 640,
  "resultPath": "../examples/log-result.txt",
  "rules": [
    {
      "pattern": "(?<ip>(?:\\d{1,3}\\.){3}\\d{1,3})",
      "actions": [
        {
          "title": "Город этого IP",
          "kind": "city",
          "command": ""
        },
        {
          "title": "Копировать команду блокирования",
          "kind": "copy",
          "command": "iptables -I INPUT -s {ip} -j DROP"
        }
      ]
    }
  ]
}
```

## Лог

Путь записан в переменной `LOG` внутри скрипта. Сейчас это `sample.log` рядом со скриптом. Чтобы читать другой файл, меняется эта строка, а не аргумент запуска.

## Позиция

Рядом со скриптом лежит `log-follow.sh.txt`. В нём одно число: сколько байт лога уже прочитано.

Следующий запуск смещается на это число и печатает только дописанное. Если файла позиции ещё нет или лог стал короче, чтение идёт с начала. Когда новых байт нет, скрипт ничего не печатает и завершается с кодом 0. Если файла лога нет, код выхода 1, текста нет.

`log-follow.sh.txt` в git не попадает.

## Как дописывать лог

`log-append.sh` в этой же папке раз в секунду добавляет одну строку в тот же `sample.log`.

```powershell
& 'C:\Program Files\Git\bin\bash.exe' 'D:\1\monitoring\monitoring\src\CommandCards\examples\log-append.sh'
```

Остановка — Ctrl+C. На карточке «Лог» включите автообновление: она заберёт новые строки.
