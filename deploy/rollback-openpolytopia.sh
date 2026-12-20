#!/usr/bin/env bash
# cspell:words bin_t chcon EUID euo getenforce journalctl ltnH mapfile maxdepth mindepth openpolytopia pipefail readlink selinux selinuxenabled sidecars sigterm sqlite3 symlink systemctl systemd umask
set -euo pipefail
umask 027

readonly SERVICE_NAME="openpolytopia.service"
readonly SERVICE_USER="openpolytopia"
readonly SERVICE_GROUP="openpolytopia"
readonly INSTALL_ROOT="/opt/openpolytopia"
readonly RELEASES_DIR="${INSTALL_ROOT}/releases"
readonly CURRENT_LINK="${INSTALL_ROOT}/current"
readonly DATA_DIR="/var/lib/openpolytopia"
readonly DB_PATH="${DATA_DIR}/openpolytopia.db"
readonly BACKUP_DIR="${DATA_DIR}/backups"
readonly ENV_FILE="/etc/openpolytopia/env"
readonly DEFAULT_PORT="6969"

ACTION="rollback"
TARGET_RELEASE=""
RESTORE_DB=""
RESTORE_LATEST_DB="false"
ASSUME_YES="false"

usage() {
  cat <<'EOF'
Usage: rollback-openpolytopia.sh [options]

Roll back the OpenPolytopia dedicated server to a previous release and
optionally restore a SQLite database backup. Must be run as root.

Options:
  --list                  List installed releases and available database backups
  --release <name>        Target release directory name (default: previous release)
  --restore-db <path>     Restore the specified SQLite backup file
  --restore-latest-db     Restore the newest backup under /var/lib/openpolytopia/backups
  --yes                   Skip interactive confirmation prompt
  -h, --help              Show this help message and exit
EOF
}

log() {
  printf '[openpolytopia-rollback] %s\n' "$*"
}

warn() {
  printf '[openpolytopia-rollback] WARNING: %s\n' "$*" >&2
}

die() {
  printf '[openpolytopia-rollback] ERROR: %s\n' "$*" >&2
  exit 1
}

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

parse_args() {
  while [[ $# -gt 0 ]]; do
    case "$1" in
      --list)
        ACTION="list"
        shift
        ;;
      --release)
        [[ $# -ge 2 ]] || die "--release requires a value"
        TARGET_RELEASE="$2"
        shift 2
        ;;
      --restore-db)
        [[ $# -ge 2 ]] || die "--restore-db requires a value"
        RESTORE_DB="$2"
        shift 2
        ;;
      --restore-latest-db)
        RESTORE_LATEST_DB="true"
        shift
        ;;
      --yes)
        ASSUME_YES="true"
        shift
        ;;
      -h|--help)
        usage
        exit 0
        ;;
      *)
        die "Unknown option: $1 (use --help for usage)"
        ;;
    esac
  done
}

list_inventory() {
  local active_real="" prev_real="" i name marker r b
  local releases=()
  local backups=()

  if [[ -L "${CURRENT_LINK}" ]]; then
    active_real="$(readlink -f "${CURRENT_LINK}" || true)"
  fi

  printf 'Releases (%s):\n' "${RELEASES_DIR}"
  if [[ -d "${RELEASES_DIR}" ]]; then
    mapfile -t releases < <(find "${RELEASES_DIR}" -mindepth 1 -maxdepth 1 -type d -name '[0-9]*-[0-9]*' | sort)
  fi
  if (( ${#releases[@]} == 0 )); then
    printf '  (none)\n'
  else
    for (( i = 0; i < ${#releases[@]}; i++ )); do
      if [[ "$(readlink -f "${releases[i]}")" == "${active_real}" && i -gt 0 ]]; then
        prev_real="$(readlink -f "${releases[i - 1]}")"
      fi
    done
    for (( i = ${#releases[@]} - 1; i >= 0; i-- )); do
      r="$(readlink -f "${releases[i]}")"
      name="$(basename "${releases[i]}")"
      marker=""
      if [[ "${r}" == "${active_real}" ]]; then
        marker=" (active)"
      elif [[ -n "${prev_real}" && "${r}" == "${prev_real}" ]]; then
        marker=" (previous)"
      fi
      printf '  %s%s\n' "${name}" "${marker}"
    done
  fi

  printf '\nDatabase backups (%s):\n' "${BACKUP_DIR}"
  if [[ -d "${BACKUP_DIR}" ]]; then
    mapfile -t backups < <(find "${BACKUP_DIR}" -maxdepth 1 -type f -name '*.db' | sort -r)
  fi
  if (( ${#backups[@]} == 0 )); then
    printf '  (none)\n'
  else
    for b in "${backups[@]}"; do
      printf '  %s\n' "${b}"
    done
  fi
}

resolve_target_release() {
  local active_real="" candidate="" i
  local releases=()

  [[ -d "${RELEASES_DIR}" ]] || die "Releases directory not found: ${RELEASES_DIR}"
  if [[ -L "${CURRENT_LINK}" ]]; then
    active_real="$(readlink -f "${CURRENT_LINK}" || true)"
  fi

  if [[ -n "${TARGET_RELEASE}" ]]; then
    if [[ "${TARGET_RELEASE}" == "${RELEASES_DIR}/"* ]]; then
      candidate="${TARGET_RELEASE}"
    else
      [[ "${TARGET_RELEASE}" != */* && "${TARGET_RELEASE}" != ".." && "${TARGET_RELEASE}" != "." ]] || \
        die "Invalid release name: ${TARGET_RELEASE}"
      candidate="${RELEASES_DIR}/${TARGET_RELEASE}"
    fi
    [[ -d "${candidate}" ]] || die "Release not found: ${candidate}"
    candidate="$(readlink -f "${candidate}")"
    [[ "${candidate}" == "${RELEASES_DIR}/"* ]] || die "Release path escapes ${RELEASES_DIR}: ${candidate}"
  else
    mapfile -t releases < <(find "${RELEASES_DIR}" -mindepth 1 -maxdepth 1 -type d -name '[0-9]*-[0-9]*' | sort)
    for (( i = ${#releases[@]} - 1; i >= 0; i-- )); do
      if [[ "$(readlink -f "${releases[i]}")" == "${active_real}" ]]; then
        if (( i > 0 )); then
          candidate="$(readlink -f "${releases[i - 1]}")"
        fi
        break
      fi
    done
    if [[ -z "${candidate}" ]]; then
      for (( i = ${#releases[@]} - 1; i >= 0; i-- )); do
        if [[ "$(readlink -f "${releases[i]}")" != "${active_real}" ]]; then
          candidate="$(readlink -f "${releases[i]}")"
          break
        fi
      done
    fi
    [[ -n "${candidate}" ]] || die "No previous release found to roll back to."
  fi

  [[ -x "${candidate}/OpenPolytopia.Server" ]] || \
    die "Target release is missing executable OpenPolytopia.Server: ${candidate}"
  printf '%s' "${candidate}"
}

resolve_backup_path() {
  local latest
  if [[ "${RESTORE_LATEST_DB}" == "true" && -n "${RESTORE_DB}" ]]; then
    die "Cannot combine --restore-db and --restore-latest-db."
  fi
  if [[ "${RESTORE_LATEST_DB}" == "true" ]]; then
    [[ -d "${BACKUP_DIR}" ]] || die "Backup directory not found: ${BACKUP_DIR}"
    latest="$(find "${BACKUP_DIR}" -maxdepth 1 -type f -name 'openpolytopia-*.db' | sort | tail -n 1 || true)"
    [[ -n "${latest}" ]] || die "No openpolytopia-*.db backups found in ${BACKUP_DIR}."
    printf '%s' "${latest}"
    return 0
  fi
  if [[ -n "${RESTORE_DB}" ]]; then
    [[ -f "${RESTORE_DB}" ]] || die "Backup file not found: ${RESTORE_DB}"
    printf '%s' "${RESTORE_DB}"
    return 0
  fi
  printf ''
}

backup_current_db_before_restore() {
  local timestamp safety_backup
  [[ -f "${DB_PATH}" ]] || return 0
  install -d -o "${SERVICE_USER}" -g "${SERVICE_GROUP}" -m 0750 "${BACKUP_DIR}"
  timestamp="$(date -u +%Y%m%d-%H%M%S)"
  safety_backup="${BACKUP_DIR}/pre-rollback-${timestamp}.db"

  if command -v sqlite3 >/dev/null 2>&1; then
    log "Creating pre-rollback safety backup via sqlite3 .backup: ${safety_backup}"
    sqlite3 "${DB_PATH}" ".backup '${safety_backup}'"
  else
    log "Creating pre-rollback safety backup copy: ${safety_backup}"
    cp -p "${DB_PATH}" "${safety_backup}"
    if [[ -f "${DB_PATH}-wal" ]]; then
      cp -p "${DB_PATH}-wal" "${safety_backup}-wal"
      chown "${SERVICE_USER}:${SERVICE_GROUP}" "${safety_backup}-wal"
      chmod 0640 "${safety_backup}-wal"
    fi
    if [[ -f "${DB_PATH}-shm" ]]; then
      cp -p "${DB_PATH}-shm" "${safety_backup}-shm"
      chown "${SERVICE_USER}:${SERVICE_GROUP}" "${safety_backup}-shm"
      chmod 0640 "${safety_backup}-shm"
    fi
  fi

  chown "${SERVICE_USER}:${SERVICE_GROUP}" "${safety_backup}"
  chmod 0640 "${safety_backup}"
}

restore_database() {
  local backup_file="$1"
  backup_current_db_before_restore

  log "Removing stale WAL/SHM sidecar files before restoring database"
  rm -f "${DB_PATH}-wal" "${DB_PATH}-shm"

  log "Restoring database from ${backup_file} to ${DB_PATH}"
  install -o "${SERVICE_USER}" -g "${SERVICE_GROUP}" -m 0640 "${backup_file}" "${DB_PATH}"
  if [[ -f "${backup_file}-wal" ]]; then
    install -o "${SERVICE_USER}" -g "${SERVICE_GROUP}" -m 0640 "${backup_file}-wal" "${DB_PATH}-wal"
  fi
  if [[ -f "${backup_file}-shm" ]]; then
    install -o "${SERVICE_USER}" -g "${SERVICE_GROUP}" -m 0640 "${backup_file}-shm" "${DB_PATH}-shm"
  fi
}

verify_service() {
  local port attempt listening=false
  port="$(read_env_value "${ENV_FILE}" "OPENPOLYTOPIA_PORT" || true)"
  [[ -n "${port}" ]] || port="${DEFAULT_PORT}"

  for (( attempt = 1; attempt <= 10; attempt++ )); do
    if systemctl is-active --quiet "${SERVICE_NAME}"; then
      if command -v ss >/dev/null 2>&1; then
        if grep -Eq ":${port}$" < <(ss -ltnH | awk '{print $4}'); then
          listening=true
          break
        fi
      else
        listening=true
        break
      fi
    fi
    sleep 1
  done

  if ! systemctl is-active --quiet "${SERVICE_NAME}"; then
    warn "${SERVICE_NAME} failed to start after rollback. Recent logs:"
    journalctl -u "${SERVICE_NAME}" -n 50 --no-pager >&2 || true
    exit 1
  fi

  if [[ "${listening}" != "true" ]]; then
    warn "${SERVICE_NAME} is active, but TCP port ${port} is not listening yet. Recent logs:"
    journalctl -u "${SERVICE_NAME}" -n 50 --no-pager >&2 || true
    exit 1
  fi

  log "Verified ${SERVICE_NAME} is active and listening on port ${port}."
}

main() {
  local current_real="" target_dir backup_file reply

  parse_args "$@"
  [[ "${EUID}" -eq 0 ]] || die "This script must be run as root."

  if [[ "${ACTION}" == "list" ]]; then
    list_inventory
    exit 0
  fi

  if [[ -L "${CURRENT_LINK}" ]]; then
    current_real="$(readlink -f "${CURRENT_LINK}" || true)"
  fi
  target_dir="$(resolve_target_release)"
  backup_file="$(resolve_backup_path)"

  printf 'Planned rollback:\n'
  printf '  Current release : %s\n' "${current_real:-<none>}"
  printf '  Target release  : %s\n' "${target_dir}"
  if [[ -n "${backup_file}" ]]; then
    printf '  Restore DB from : %s\n' "${backup_file}"
  else
    printf '  Restore DB      : no (keep existing database)\n'
  fi

  if [[ "${ASSUME_YES}" != "true" ]]; then
    read -r -p 'Proceed with rollback? [y/N] ' reply
    if [[ ! "${reply}" =~ ^[Yy]$ ]]; then
      log "Rollback cancelled."
      exit 0
    fi
  fi

  if systemctl is-active --quiet "${SERVICE_NAME}"; then
    log "Stopping ${SERVICE_NAME} gracefully (SIGTERM)"
    systemctl stop "${SERVICE_NAME}"
  fi

  if [[ -n "${backup_file}" ]]; then
    restore_database "${backup_file}"
  fi

  if selinux_enabled && command -v chcon >/dev/null 2>&1; then
    log "Applying SELinux context bin_t to ${target_dir}"
    chcon -R -t bin_t "${target_dir}"
  fi

  log "Atomically switching ${CURRENT_LINK} -> ${target_dir}"
  ln -sfn "${target_dir}" "${INSTALL_ROOT}/current.tmp"
  mv -Tf "${INSTALL_ROOT}/current.tmp" "${CURRENT_LINK}"

  log "Starting ${SERVICE_NAME}"
  systemctl start "${SERVICE_NAME}"
  verify_service

  log "Rollback complete: active release is ${target_dir}"
}

main "$@"
