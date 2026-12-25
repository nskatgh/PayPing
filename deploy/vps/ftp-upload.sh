#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 4 ]]; then
  echo "Usage: ftp-upload.sh <host> <user> <password> <local-dir>" >&2
  exit 1
fi

host="$1"
user="$2"
password="$3"
local_dir="$4"

if [[ ! -d "$local_dir" ]]; then
  echo "Local directory not found: $local_dir" >&2
  exit 1
fi

ftp_quote() {
  curl --show-error --silent --max-time 60 --ftp-pasv \
    --user "${user}:${password}" \
    --quote "$1" \
    "ftp://${host}/" \
    --output /dev/null
}

upload_once() {
  local source_file="$1"
  local remote_path="$2"

  curl --fail --show-error --silent --max-time 120 --ftp-pasv --ftp-create-dirs \
    --user "${user}:${password}" \
    --upload-file "$source_file" \
    "ftp://${host}/${remote_path}"
}

rename_locked_file() {
  local remote_path="$1"
  local parked_path="${remote_path}.deployold"

  ftp_quote "DELE ${parked_path}" || true
  ftp_quote "RNFR ${remote_path}"
  ftp_quote "RNTO ${parked_path}"
}

upload_file() {
  local source_file="$1"
  local remote_path="$2"
  local attempt

  for attempt in 1 2 3 4 5 6; do
    if upload_once "$source_file" "$remote_path"; then
      echo "Uploaded ${remote_path}"
      ftp_quote "DELE ${remote_path}.deployold" || true
      return 0
    fi

    echo "Upload blocked for ${remote_path}; renaming the locked file and retrying." >&2
    if rename_locked_file "$remote_path" && upload_once "$source_file" "$remote_path"; then
      echo "Uploaded ${remote_path} after renaming the locked file"
      return 0
    fi

    echo "Retry ${attempt} for ${remote_path}" >&2
    sleep $((attempt * 3))
  done

  echo "Failed to upload ${remote_path}. The Worker process is still locking this file." >&2
  return 1
}

while IFS= read -r -d '' source_file; do
  relative_path="${source_file#"$local_dir"/}"
  relative_path="${relative_path#/}"

  case "$relative_path" in
    web.config|app_offline.htm|logs/*|migrate-initial.sql|*.deployold|deploy-*.flag|Watch-PayPingWorkerDeploy.ps1)
      echo "Skipping ${relative_path}"
      continue
      ;;
  esac

  upload_file "$source_file" "$relative_path"
done < <(find "$local_dir" -type f -print0)
