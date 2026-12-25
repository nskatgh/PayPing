#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 4 ]]; then
  echo "Usage: wait-ftp-file.sh <host> <user> <password> <remote-file>" >&2
  exit 1
fi

host="$1"
user="$2"
password="$3"
remote_file="$4"

for attempt in $(seq 1 40); do
  if curl --fail --silent --max-time 20 --ftp-pasv \
    --user "${user}:${password}" \
    "ftp://${host}/${remote_file}" \
    --output /dev/null; then
    echo "Found ${remote_file}"
    exit 0
  fi

  echo "Waiting for ${remote_file} (${attempt}/40)"
  sleep 3
done

echo "Timed out waiting for ${remote_file}. Install the VPS watcher task 'PayPing Worker Deploy Watcher'." >&2
exit 1
