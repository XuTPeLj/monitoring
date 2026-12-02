#!/bin/bash
# Раз в секунду дописывает одну строку в тот же лог, что читает log-follow.sh.

set -eu

SCRIPT="$(cd "$(dirname "$0")" && pwd)/$(basename "$0")"
LOG="$(dirname "$SCRIPT")/sample.log"

ips=(8.8.8.8 1.1.1.1 9.9.9.9 208.67.222.222)
i=0

while true; do
  ip="${ips[$((i % ${#ips[@]}))]}"
  port=$((50000 + (i % 10000)))
  printf '%s sshd Failed password for root from %s port %s\n' "$(date '+%Y-%m-%d %H:%M:%S')" "$ip" "$port" >> "$LOG"
  i=$((i + 1))
  sleep 1
done
