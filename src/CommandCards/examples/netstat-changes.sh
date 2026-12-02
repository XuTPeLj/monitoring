#!/bin/bash
# Снимает слушающие TCP-порты и печатает только строки, которых не было в прошлом снимке,
# и строки, которые пропали. Своих сообщений нет.
# Сначала netstat -ntlp. Если команды нет, ss -ntlp — тот же список портов и процессов.

set -eu

SCRIPT="$(cd "$(dirname "$0")" && pwd)/$(basename "$0")"
STATE="${SCRIPT}.txt"
CURRENT="$(mktemp)"
trap 'rm -f "$CURRENT"' EXIT

capture() {
  local out="$1"
  if command -v wsl.exe >/dev/null 2>&1; then
    if wsl.exe -e netstat -ntlp >"$out" 2>/dev/null; then
      return 0
    fi
    if wsl.exe -e ss -ntlp >"$out" 2>/dev/null; then
      return 0
    fi
  fi
  if netstat -ntlp >"$out" 2>/dev/null; then
    return 0
  fi
  if ss -ntlp >"$out" 2>/dev/null; then
    return 0
  fi
  return 1
}

if ! capture "$CURRENT.raw"; then
  rm -f "$CURRENT.raw"
  exit 1
fi

# Только строки портов. Переносы сохраняем: [:space:] в tr съел бы их вместе с пробелами.
tr -d '\r' < "$CURRENT.raw" | tr -s ' \t' ' ' | sed 's/^ //;s/ $//' | grep -E '^(tcp|LISTEN) ' | sort -u > "$CURRENT" || true
rm -f "$CURRENT.raw"

if [ ! -s "$CURRENT" ]; then
  exit 1
fi

if [ ! -f "$STATE" ]; then
  cp "$CURRENT" "$STATE"
  exit 0
fi

added="$(grep -vxF -f "$STATE" "$CURRENT" || true)"
removed="$(grep -vxF -f "$CURRENT" "$STATE" || true)"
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
