#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 4 ]]; then
  echo "Usage: ftp-has-changes.sh <host> <user> <password> <local-dir>" >&2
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

build_local_manifest() {
  : > "$local_manifest"
  while IFS= read -r -d '' source_file; do
    relative_path="${source_file#"$local_dir"/}"
    relative_path="${relative_path#/}"

    case "$relative_path" in
      web.config|app_offline.htm|logs/*|migrate-initial.sql|*.pdb|*.deployold|deploy-*.flag|Watch-PayPingWorkerDeploy.ps1|"$manifest_name")
        continue
        ;;
    esac

    hash="$(sha256sum "$source_file" | awk '{print $1}')"
    printf '%s  %s\n' "$hash" "$relative_path" >> "$local_manifest"
  done < <(find "$local_dir" -type f -print0)
  sort -k2 "$local_manifest" -o "$local_manifest"
}

build_local_manifest

if ! curl --fail --silent --max-time 30 --connect-timeout 15 --ftp-pasv \
  --user "${user}:${password}" \
  "ftp://${host}/${manifest_name}" \
  --output "$remote_manifest"; then
  echo "No remote manifest found. All published files will be uploaded."
  cat "$local_manifest"
  exit 0
fi

changed=0
while IFS= read -r line; do
  [[ -z "$line" ]] && continue
  hash="${line%%  *}"
  relative_path="${line#*  }"
  remote_hash="$(awk -v path="$relative_path" '$2 == path { print $1 }' "$remote_manifest" | tail -n 1)"
  if [[ "$hash" != "$remote_hash" ]]; then
    echo "Changed: ${relative_path}"
    changed=1
  fi
done < "$local_manifest"

if [[ "$changed" -eq 0 ]]; then
  echo "No published file changes detected."
  exit 2
fi
