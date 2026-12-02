#!/bin/bash
# Печатает только новые байты лога. Своих сообщений нет.
# Путь к логу задаётся в LOG и аргументом не передаётся.
# Позиция — число байт при последнем чтении — лежит рядом со скриптом
# в файле с именем этого скрипта и суффиксом .txt.

set -eu

SCRIPT="$(cd "$(dirname "$0")" && pwd)/$(basename "$0")"

# Лог. Меняется здесь.
LOG="$(dirname "$SCRIPT")/sample.log"
STATE="${SCRIPT}.txt"

if [ ! -f "$LOG" ]; then
  exit 1
fi

size=$(wc -c < "$LOG" | tr -d '[:space:]')
offset=0

if [ -f "$STATE" ]; then
  offset=$(tr -cd '0-9' < "$STATE" 2>/dev/null || true)
  if [ -z "$offset" ]; then
    offset=0
  fi
fi

if [ "$offset" -gt "$size" ]; then
  offset=0
fi

if [ "$offset" -eq "$size" ]; then
  exit 0
fi

dd if="$LOG" iflag=skip_bytes,count_bytes skip="$offset" count="$((size - offset))" status=none 2>/dev/null
printf '%s\n' "$size" > "$STATE"
