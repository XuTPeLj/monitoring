#!/bin/bash
# Запускает COMMAND и печатает только строки, которые появились или пропали
# с прошлого запуска. Лишние пробелы и табы при сравнении схлопываются.
# Своих сообщений нет.

set -eu

# Команда. Меняется здесь.
COMMAND="wsl.exe -e netstat -ntlp"

SCRIPT="$(cd "$(dirname "$0")" && pwd)/$(basename "$0")"
STATE="${SCRIPT}.txt"
CURRENT="$(mktemp)"
RAW="$(mktemp)"
trap 'rm -f "$CURRENT" "$RAW"' EXIT

set +e
bash -c "$COMMAND" >"$RAW" 2>/dev/null
status=$?
set -e
if [ "$status" -ne 0 ]; then
  exit "$status"
fi

# Переносы строк не трогаем. Внутри строки несколько пробелов или табов становятся одним пробелом.
tr -d '\r' < "$RAW" | sed 's/[[:space:]]\+/ /g; s/^ //; s/ $//' | grep -v '^$' | sort -u > "$CURRENT" || true

if [ ! -f "$STATE" ]; then
  cp "$CURRENT" "$STATE"
  exit 0
fi

if [ -s "$STATE" ]; then
  added="$(grep -vxF -f "$STATE" "$CURRENT" || true)"
else
  added="$(cat "$CURRENT" 2>/dev/null || true)"
fi

if [ -s "$CURRENT" ]; then
  removed="$(grep -vxF -f "$CURRENT" "$STATE" || true)"
else
  removed="$(cat "$STATE" 2>/dev/null || true)"
fi

cp "$CURRENT" "$STATE"

print_lines() {
  local mark="$1"
  local text="$2"
  [ -n "$text" ] || return 0
  while IFS= read -r line; do
    [ -n "$line" ] && printf '%s %s\n' "$mark" "$line"
  done <<EOF
$text
EOF
}

print_lines '+' "$added"
print_lines '-' "$removed"
