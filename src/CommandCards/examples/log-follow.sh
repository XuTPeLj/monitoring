#!/bin/bash
# Печатает только новые байты лога. Своих сообщений нет.
#
# log-follow.sh ФАЙЛ [ФАЙЛ_ПОЗИЦИИ] [follow|from-start]
#
# follow: если позиции ещё нет, запоминает конец и ничего не печатает.
# from-start: если позиции нет, печатает файл с начала.
# Дальше каждый запуск добирает только дописанное.
# Если лог стал короче, чтение начинается сначала.

set -eu

LOG="${1:-}"
STATE="${2:-}"
MODE="${3:-follow}"

if [ -z "$LOG" ] || [ ! -f "$LOG" ]; then
  exit 1
fi

if [ -z "$STATE" ]; then
  STATE="${LOG}.offset"
fi

size=$(wc -c < "$LOG" | tr -d '[:space:]')
offset=0

if [ -f "$STATE" ]; then
  offset=$(tr -cd '0-9' < "$STATE" 2>/dev/null || true)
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

dd if="$LOG" iflag=skip_bytes,count_bytes skip="$offset" count="$((size - offset))" status=none 2>/dev/null
printf '%s\n' "$size" > "$STATE"
