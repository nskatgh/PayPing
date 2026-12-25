#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
host="${VPS_FTP_HOST:?}"
api_user="${VPS_FTP_API_USER:?}"
worker_user="${VPS_FTP_WORKER_USER:?}"
api_password="${API_FTP_PASSWORD:?}"
worker_password="${WORKER_FTP_PASSWORD:?}"
api_dir="${1:-./publish/api}"
worker_dir="${2:-./publish/worker}"

api_changed=false
worker_changed=false
api_taken_offline=false
worker_stop_requested=false

ftp_upload() {
  local user="$1"
  local password="$2"
  local local_file="$3"
  local remote_file="$4"
  curl --fail --show-error --silent --max-time 30 --connect-timeout 15 --ftp-pasv \
    --user "${user}:${password}" \
    --upload-file "$local_file" \
    "ftp://${host}/${remote_file}"
}

ftp_delete() {
  local user="$1"
  local password="$2"
  local remote_file="$3"
  curl --show-error --silent --max-time 30 --connect-timeout 15 --ftp-pasv \
    --user "${user}:${password}" \
    --quote "DELE ${remote_file}" \
    "ftp://${host}/" \
    --output /dev/null || true
}

has_changes() {
  local user="$1"
  local password="$2"
  local local_dir="$3"
  local status=0

  set +e
  "${script_dir}/ftp-has-changes.sh" "$host" "$user" "$password" "$local_dir"
  status=$?
  set -e

  if [[ "$status" -eq 0 ]]; then
    return 0
  fi
  if [[ "$status" -eq 2 ]]; then
    return 1
  fi
  exit "$status"
}

bring_apps_back() {
  if [[ "$api_taken_offline" == true ]]; then
    ftp_delete "$api_user" "$api_password" "app_offline.htm"
    api_taken_offline=false
  fi

  if [[ "$worker_stop_requested" == true ]]; then
    printf '%s\n' 'start' > ./deploy-start-worker.flag
    ftp_upload "$worker_user" "$worker_password" ./deploy-start-worker.flag "deploy-start-worker.flag" || true
    worker_stop_requested=false
  fi
}

trap bring_apps_back EXIT

chmod +x "${script_dir}/ftp-upload.sh" "${script_dir}/ftp-has-changes.sh" "${script_dir}/wait-ftp-file.sh"

rm -f "${api_dir}/web.config" "${worker_dir}/web.config"
printf '%s\n' 'PayPing is deploying. Please retry in a minute.' > ./app_offline.htm
printf '%s\n' 'stop' > ./deploy-stop-worker.flag
printf '%s\n' 'start' > ./deploy-start-worker.flag

curl --fail --show-error --silent --max-time 30 --connect-timeout 15 --ftp-pasv --user "${api_user}:${api_password}" "ftp://${host}/" --output /dev/null
curl --fail --show-error --silent --max-time 30 --connect-timeout 15 --ftp-pasv --user "${worker_user}:${worker_password}" "ftp://${host}/" --output /dev/null

if has_changes "$api_user" "$api_password" "$api_dir"; then
  api_changed=true
fi

if has_changes "$worker_user" "$worker_password" "$worker_dir"; then
  worker_changed=true
fi

if [[ "$api_changed" == true ]]; then
  ftp_upload "$api_user" "$api_password" ./app_offline.htm "app_offline.htm"
  api_taken_offline=true
  sleep 10
  "${script_dir}/ftp-upload.sh" "$host" "$api_user" "$api_password" "$api_dir"
else
  echo "API files unchanged. Skipping API upload."
fi

if [[ "$worker_changed" == true ]]; then
  ftp_upload "$worker_user" "$worker_password" ./deploy-stop-worker.flag "deploy-stop-worker.flag"
  worker_stop_requested=true
  "${script_dir}/wait-ftp-file.sh" "$host" "$worker_user" "$worker_password" "deploy-worker-stopped.flag"
  "${script_dir}/ftp-upload.sh" "$host" "$worker_user" "$worker_password" "$worker_dir"
  ftp_upload "$worker_user" "$worker_password" "${script_dir}/Watch-PayPingWorkerDeploy.ps1" "Watch-PayPingWorkerDeploy.ps1"
else
  echo "Worker files unchanged. Skipping Worker upload."
fi

bring_apps_back
trap - EXIT

if [[ "$api_changed" == true ]]; then
  sleep 10
  curl --fail --show-error --retry 8 --retry-delay 5 --retry-all-errors --max-time 20 "https://api.payping.cimmple.com/health/live"
  curl --fail --show-error --retry 8 --retry-delay 5 --retry-all-errors --max-time 20 "https://api.payping.cimmple.com/health/ready"
fi
