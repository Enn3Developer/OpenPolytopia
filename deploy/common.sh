#!/usr/bin/env bash
# What setup-openpolytopia.sh and rollback-openpolytopia.sh have in common. It has to be next to them.
# cspell:words getenforce journalctl ltnH openpolytopia selinuxenabled systemctl
# shellcheck disable=SC2034 # The names are for whoever reads this file in.

readonly SERVICE_NAME="openpolytopia.service"
readonly SERVICE_USER="openpolytopia"
readonly SERVICE_GROUP="openpolytopia"
readonly INSTALL_ROOT="/opt/openpolytopia"
readonly RELEASES_DIR="${INSTALL_ROOT}/releases"
readonly CURRENT_LINK="${INSTALL_ROOT}/current"
readonly DATA_DIR="/var/lib/openpolytopia"
readonly DB_PATH="${DATA_DIR}/openpolytopia.db"
readonly BACKUP_DIR="${DATA_DIR}/backups"
readonly CONFIG_DIR="/etc/openpolytopia"
readonly ENV_FILE="${CONFIG_DIR}/env"
readonly DEFAULT_PORT="6969"
readonly DEFAULT_BIND_ADDRESS="0.0.0.0"

# How many seconds a server has to open its door, as long as it's alive: before that it reads all the matches that are being played.
readonly MOST_PATIENCE=60
# How many seconds it may look dead before nobody believes in it any more.
readonly LEAST_PATIENCE=10

# Everything that is said goes to stderr: some functions answer on stdout.
log() {
  printf '[%s] %s\n' "$(basename "$0" .sh)" "$*" >&2
}

warn() {
  log "WARNING: $*"
}

die() {
  log "ERROR: $*"
  exit 1
}

# read_env_value <file> <key>: the last value of a key in a file with lines like KEY=value or KEY="value".
read_env_value() {
  local file="$1"
  local key="$2"
  local line value
  [[ -f "${file}" ]] || return 1
  line="$(grep -E "^${key}=" "${file}" | tail -n 1 || true)"
  [[ -n "${line}" ]] || return 1
  value="${line#*=}"
  if [[ "${value}" == \"*\" && "${value}" == *\" ]]; then
    value="${value#\"}"
    value="${value%\"}"
  elif [[ "${value}" == \'*\' && "${value}" == *\' ]]; then
    value="${value#\'}"
    value="${value%\'}"
  fi
  printf '%s' "${value}"
}

selinux_enabled() {
  if command -v selinuxenabled >/dev/null 2>&1; then
    selinuxenabled
    return $?
  fi
  if command -v getenforce >/dev/null 2>&1; then
    [[ "$(getenforce)" != "Disabled" ]]
    return $?
  fi
  return 1
}

# is_listening <port>: whether somebody has opened that port; without a way to find out, it's believed.
is_listening() {
  ! command -v ss >/dev/null 2>&1 || grep -Eq ":$1\$" < <(ss -ltnH | awk '{print $4}')
}

# wait_for_service <port>: waits until the server listens. If it doesn't, the last lines of its log say why.
wait_for_service() {
  local port="$1" seconds dead=0
  for (( seconds = 0; seconds < MOST_PATIENCE && dead < LEAST_PATIENCE; seconds++ )); do
    if ! systemctl is-active --quiet "${SERVICE_NAME}"; then
      dead=$((dead + 1))
    elif is_listening "${port}"; then
      log "${SERVICE_NAME} is active and listening on port ${port}."
      return 0
    fi
    sleep 1
  done
  if (( dead >= LEAST_PATIENCE )); then
    warn "${SERVICE_NAME} doesn't stay active. Recent logs:"
  else
    warn "${SERVICE_NAME} is active, but nobody listens on TCP port ${port}. Recent logs:"
  fi
  journalctl -u "${SERVICE_NAME}" -n 50 --no-pager >&2 || true
  return 1
}
