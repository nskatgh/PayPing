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
manifest_name=".deploy-manifest"
remote_manifest="$(mktemp)"
local_manifest="$(mktemp)"

cleanup() {
  rm -f "$remote_manifest" "$local_manifest"
}
trap cleanup EXIT

if [[ ! -d "$local_dir" ]]; then
  echo "Local directory not found: $local_dir" >&2
  exit 1
fi

ftp_quote() {
  curl --show-error --silent --max-time 20 --connect-timeout 15 --ftp-pasv \
    --user "${user}:${password}" \
    --quote "$1" \
    "ftp://${host}/" \
    --output /dev/null
}

upload_once() {
  local source_file="$1"
  local remote_path="$2"

  curl --fail --show-error --silent --max-time 45 --connect-timeout 15 --ftp-pasv --ftp-create-dirs \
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

  for attempt in 1 2 3 4; do
    if upload_once "$source_file" "$remote_path"; then
      echo "Uploaded ${remote_path}"
      return 0
    fi

    echo "Upload failed for ${remote_path}; retrying." >&2
    if rename_locked_file "$remote_path" && upload_once "$source_file" "$remote_path"; then
      echo "Uploaded ${remote_path} after renaming the locked file"
      ftp_quote "DELE ${remote_path}.deployold" || true
      return 0
    fi

    echo "Retry ${attempt} for ${remote_path}" >&2
    sleep $((attempt * 2))
  done

  echo "Failed to upload ${remote_path}. The Worker process is still locking this file." >&2
  return 1
}

should_skip() {
  local relative_path="$1"
  case "$relative_path" in
    web.config|app_offline.htm|logs/*|migrate-initial.sql|*.pdb|*.deployold|deploy-*.flag|Watch-PayPingWorkerDeploy.ps1|"$manifest_name")
      return 0
      ;;
  esac
  return 1
}

remote_hash_for() {
  local relative_path="$1"
  awk -v path="$relative_path" '$2 == path { print $1 }' "$remote_manifest" | tail -n 1
}

if ! curl --fail --silent --max-time 30 --connect-timeout 15 --ftp-pasv \
  --user "${user}:${password}" \
  "ftp://${host}/${manifest_name}" \
  --output "$remote_manifest"; then
  : > "$remote_manifest"
  echo "No remote manifest found. Uploading all published files."
fi

uploaded=0
while IFS= read -r -d '' source_file; do
  relative_path="${source_file#"$local_dir"/}"
  relative_path="${relative_path#/}"

  if should_skip "$relative_path"; then
    echo "Skipping ${relative_path}"
    continue
  fi

  hash="$(sha256sum "$source_file" | awk '{print $1}')"
  printf '%s  %s\n' "$hash" "$relative_path" >> "$local_manifest"

  if [[ "$hash" == "$(remote_hash_for "$relative_path")" ]]; then
    echo "Unchanged ${relative_path}"
    continue
  fi

  upload_file "$source_file" "$relative_path"
  uploaded=$((uploaded + 1))
done < <(find "$local_dir" -type f -print0)

sort -k2 "$local_manifest" -o "$local_manifest"
upload_file "$local_manifest" "$manifest_name"
echo "Uploaded ${uploaded} changed file(s)."
