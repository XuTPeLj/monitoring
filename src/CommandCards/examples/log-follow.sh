#!/bin/bash
# Печатает строки, которые дописались в лог с прошлого запуска.
# Позиция хранится в файле смещения (байты).
#
# log-follow.sh ФАЙЛ [ФАЙЛ_ПОЗИЦИИ] [follow|from-start]
#
# follow (по умолчанию): если позиции ещё нет, запоминает конец и ничего не печатает.
# from-start: если позиции нет, печатает файл с начала.
# Дальше каждый запуск добирает только новые байты.
# Если лог стал короче (ротация), чтение начинается сначала.

set -eu
set -o pipefail

LOG="${1:-}"
STATE="${2:-}"
MODE="${3:-follow}"

if [ -z "$LOG" ]; then
  echo "Укажите файл лога." >&2
  echo "log-follow.sh ФАЙЛ [ФАЙЛ_ПОЗИЦИИ] [follow|from-start]" >&2
  exit 1
fi

if [ ! -f "$LOG" ]; then
  echo "Нет файла: $LOG" >&2
  exit 1
fi

if [ -z "$STATE" ]; then
  STATE="${LOG}.offset"
fi

size=$(wc -c < "$LOG" | tr -d '[:space:]')
offset=0

if [ -f "$STATE" ]; then
  offset=$(tr -cd '0-9' < "$STATE" || true)
  if [ -z "$offset" ]; then
    offset=0
  fi
elif [ "$MODE" != "from-start" ]; then
  printf '%s\n' "$size" > "$STATE"
  exit 0
fi

if [ "$offset" -gt "$size" ]; then
  offset=0
fi

if [ "$offset" -eq "$size" ]; then
  exit 0
fi

tail -c +$((offset + 1)) "$LOG" | head -c $((size - offset))
printf '%s\n' "$size" > "$STATE"
