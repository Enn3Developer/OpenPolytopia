#!/usr/bin/env bash
# cspell:words acme bin_t cert-sync chcon coreclr dotnet EUID euo fcontext firewalld getenforce getent groupadd HHMMSS inkey journalctl ltnH mapfile maxdepth mindepth mktemp nologin noout oneshot openpolytopia passout pkcs12 pipefail readlink restorecon rhel rwx sandboxing selinux selinuxenabled semanage sha256sum sidecars sigterm sqlite3 SUIDSGID symlink systemctl systemd umask useradd XXXXXX YYYYMMDD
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
readonly CONFIG_DIR="/etc/openpolytopia"
readonly ENV_FILE="${CONFIG_DIR}/env"
readonly CERT_SYNC_ENV_FILE="${CONFIG_DIR}/cert-sync.env"
readonly TLS_PFX="${CONFIG_DIR}/tls.pfx"
readonly CERT_SYNC_SCRIPT="/usr/local/bin/openpolytopia-cert-sync.sh"
readonly CERT_SYNC_SERVICE="openpolytopia-cert-sync.service"
readonly CERT_SYNC_TIMER="openpolytopia-cert-sync.timer"
readonly DEFAULT_PORT="6969"
readonly DEFAULT_BIND_ADDRESS="0.0.0.0"
readonly DEFAULT_KEEP_RELEASES="5"
readonly DEFAULT_KEEP_BACKUPS="14"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEFAULT_SOURCE_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"

DOMAIN="${OPENPOLYTOPIA_DOMAIN:-${DOMAIN:-}}"
SOURCE_DIR="${SOURCE_DIR:-${DEFAULT_SOURCE_DIR}}"
PUBLISH_DIR="${PUBLISH_DIR:-}"
PORT="${OPENPOLYTOPIA_PORT:-${DEFAULT_PORT}}"
BIND_ADDRESS="${OPENPOLYTOPIA_BIND_ADDRESS:-${DEFAULT_BIND_ADDRESS}}"
KEEP_RELEASES="${KEEP_RELEASES:-${DEFAULT_KEEP_RELEASES}}"
KEEP_BACKUPS="${KEEP_BACKUPS:-${DEFAULT_KEEP_BACKUPS}}"
CADDY_CERT_DIR="${CADDY_CERT_DIR:-}"
SELF_CONTAINED="${SELF_CONTAINED:-false}"

STAGE_DIR=""
TMP_FILES=()

cleanup() {
  local f
  if [[ -n "${STAGE_DIR}" && -d "${STAGE_DIR}" ]]; then
    rm -rf "${STAGE_DIR}"
  fi
  for f in "${TMP_FILES[@]:-}"; do
    if [[ -n "${f}" && -e "${f}" ]]; then
      rm -f "${f}"
    fi
  done
}
trap cleanup EXIT

usage() {
  cat <<'EOF'
Usage: setup-openpolytopia.sh [options]

Deploy or upgrade the OpenPolytopia dedicated server on Linux (RHEL / EL10).
Must be run as root.

Options:
  --domain <hostname>        TLS hostname matching the Caddy certificate (required on first install)
  --source-dir <path>        Repository root containing OpenPolytopia.Server (default: repo root)
  --publish-dir <path>       Use pre-published server artifacts instead of running dotnet publish
  --port <port>              TCP port to listen on (default: 6969, env: OPENPOLYTOPIA_PORT)
  --bind-address <addr>      Bind IP address (default: 0.0.0.0, env: OPENPOLYTOPIA_BIND_ADDRESS)
  --keep-releases <count>    Number of releases to retain (default: 5, env: KEEP_RELEASES)
  --keep-backups <count>     Number of database backups to retain (default: 14, env: KEEP_BACKUPS)
  --caddy-cert-dir <path>    Explicit Caddy certificate directory override (env: CADDY_CERT_DIR)
  --self-contained [bool]    Publish self-contained linux-x64 build (default: false)
  -h, --help                 Show this help message and exit
EOF
}

log() {
  printf '[openpolytopia-setup] %s\n' "$*" >&2
}

warn() {
  printf '[openpolytopia-setup] WARNING: %s\n' "$*" >&2
}

die() {
  printf '[openpolytopia-setup] ERROR: %s\n' "$*" >&2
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

is_positive_int() {
  [[ "$1" =~ ^[0-9]+$ ]] && (( $1 >= 1 ))
}

is_loopback_address() {
  local addr="$1"
  [[ "${addr}" == "127.0.0.1" || "${addr}" == "::1" || "${addr}" == "localhost" || "${addr}" =~ ^127\. ]]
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
      --domain)
        [[ $# -ge 2 ]] || die "--domain requires a value"
        DOMAIN="$2"
        shift 2
        ;;
      --source-dir)
        [[ $# -ge 2 ]] || die "--source-dir requires a value"
        SOURCE_DIR="$2"
        shift 2
        ;;
      --publish-dir)
        [[ $# -ge 2 ]] || die "--publish-dir requires a value"
        PUBLISH_DIR="$2"
        shift 2
        ;;
      --port)
        [[ $# -ge 2 ]] || die "--port requires a value"
        PORT="$2"
        shift 2
        ;;
      --bind-address)
        [[ $# -ge 2 ]] || die "--bind-address requires a value"
        BIND_ADDRESS="$2"
        shift 2
        ;;
      --keep-releases)
        [[ $# -ge 2 ]] || die "--keep-releases requires a value"
        KEEP_RELEASES="$2"
        shift 2
        ;;
      --keep-backups)
        [[ $# -ge 2 ]] || die "--keep-backups requires a value"
        KEEP_BACKUPS="$2"
        shift 2
        ;;
      --caddy-cert-dir)
        [[ $# -ge 2 ]] || die "--caddy-cert-dir requires a value"
        CADDY_CERT_DIR="$2"
        shift 2
        ;;
      --self-contained)
        if [[ $# -ge 2 && ( "$2" == "true" || "$2" == "false" ) ]]; then
          SELF_CONTAINED="$2"
          shift 2
        else
          SELF_CONTAINED="true"
          shift
        fi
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

validate_inputs() {
  [[ "${EUID}" -eq 0 ]] || die "This script must be run as root."

  if [[ -z "${DOMAIN}" && -f "${CERT_SYNC_ENV_FILE}" ]]; then
    DOMAIN="$(read_env_value "${CERT_SYNC_ENV_FILE}" "DOMAIN" || true)"
  fi
  if [[ -z "${CADDY_CERT_DIR}" && -f "${CERT_SYNC_ENV_FILE}" ]]; then
    CADDY_CERT_DIR="$(read_env_value "${CERT_SYNC_ENV_FILE}" "CADDY_CERT_DIR" || true)"
  fi

  [[ -n "${DOMAIN}" ]] || die "Domain is required. Pass --domain <hostname> or set OPENPOLYTOPIA_DOMAIN."
  [[ "${DOMAIN}" =~ ^[A-Za-z0-9.-]+$ ]] || die "Invalid domain name: ${DOMAIN}"

  if ! [[ "${PORT}" =~ ^[0-9]+$ ]] || (( 10#${PORT} < 1 || 10#${PORT} > 65535 )); then
    die "Invalid port: ${PORT}"
  fi
  [[ -n "${BIND_ADDRESS}" && ! "${BIND_ADDRESS}" =~ [[:space:]] ]] || die "Invalid bind address: ${BIND_ADDRESS}"
  is_positive_int "${KEEP_RELEASES}" || die "Invalid --keep-releases value: ${KEEP_RELEASES}"
  is_positive_int "${KEEP_BACKUPS}" || die "Invalid --keep-backups value: ${KEEP_BACKUPS}"
  [[ "${SELF_CONTAINED}" == "true" || "${SELF_CONTAINED}" == "false" ]] || die "Invalid --self-contained value: ${SELF_CONTAINED}"

  command -v systemctl >/dev/null 2>&1 || die "systemctl is required."
  command -v openssl >/dev/null 2>&1 || die "openssl is required."

  if [[ -n "${PUBLISH_DIR}" ]]; then
    [[ -d "${PUBLISH_DIR}" ]] || die "Publish directory not found: ${PUBLISH_DIR}"
  else
    command -v dotnet >/dev/null 2>&1 || die "dotnet SDK is required when --publish-dir is not provided."
    [[ -f "${SOURCE_DIR}/OpenPolytopia.Server/OpenPolytopia.Server.csproj" ]] || \
      die "Server project not found under ${SOURCE_DIR}/OpenPolytopia.Server/OpenPolytopia.Server.csproj"
  fi
}

ensure_account_and_dirs() {
  if ! getent group "${SERVICE_GROUP}" >/dev/null 2>&1; then
    log "Creating system group ${SERVICE_GROUP}"
    groupadd --system "${SERVICE_GROUP}"
  fi
  if ! id -u "${SERVICE_USER}" >/dev/null 2>&1; then
    log "Creating system user ${SERVICE_USER}"
    useradd --system \
      --gid "${SERVICE_GROUP}" \
      --home-dir "${DATA_DIR}" \
      --no-create-home \
      --shell /sbin/nologin \
      "${SERVICE_USER}"
  fi

  install -d -o root -g "${SERVICE_GROUP}" -m 0750 "${INSTALL_ROOT}" "${RELEASES_DIR}"
  install -d -o "${SERVICE_USER}" -g "${SERVICE_GROUP}" -m 0750 "${DATA_DIR}" "${BACKUP_DIR}"
  install -d -o root -g "${SERVICE_GROUP}" -m 0750 "${CONFIG_DIR}"
}

build_and_stage_release() {
  local timestamp="$1"
  local target_dir="${RELEASES_DIR}/${timestamp}"
  if [[ -e "${target_dir}" ]]; then
    target_dir="${RELEASES_DIR}/${timestamp}-$$"
  fi

  STAGE_DIR="${RELEASES_DIR}/.stage-${timestamp}-$$"
  mkdir -p "${STAGE_DIR}"

  if [[ -n "${PUBLISH_DIR}" ]]; then
    log "Copying pre-published artifacts from ${PUBLISH_DIR}"
    cp -a "${PUBLISH_DIR}/." "${STAGE_DIR}/"
  else
    log "Publishing OpenPolytopia.Server (Release, linux-x64, self-contained=${SELF_CONTAINED})"
    dotnet publish "${SOURCE_DIR}/OpenPolytopia.Server/OpenPolytopia.Server.csproj" \
      -c Release \
      -r linux-x64 \
      --self-contained "${SELF_CONTAINED}" \
      -o "${STAGE_DIR}"
  fi

  [[ -f "${STAGE_DIR}/OpenPolytopia.Server" ]] || \
    die "Expected server binary not found: ${STAGE_DIR}/OpenPolytopia.Server"

  chown -R "root:${SERVICE_GROUP}" "${STAGE_DIR}"
  chmod -R g+rX,o-rwx "${STAGE_DIR}"
  chmod 0750 "${STAGE_DIR}/OpenPolytopia.Server"

  mv "${STAGE_DIR}" "${target_dir}"
  STAGE_DIR=""
  printf '%s' "${target_dir}"
}

write_env_files() {
  local tls_password=""
  local tmp_env tmp_cert_env

  if [[ -f "${ENV_FILE}" ]]; then
    tls_password="$(read_env_value "${ENV_FILE}" "OPENPOLYTOPIA_TLS_PASSWORD" || true)"
  fi
  if [[ -z "${tls_password}" ]]; then
    log "Generating new PKCS#12 TLS password in ${ENV_FILE}"
    tls_password="$(openssl rand -hex 24)"
  else
    log "Preserving existing OPENPOLYTOPIA_TLS_PASSWORD from ${ENV_FILE}"
  fi

  tmp_env="$(mktemp "${CONFIG_DIR}/.env.XXXXXX")"
  TMP_FILES+=("${tmp_env}")
  cat > "${tmp_env}" <<EOF
OPENPOLYTOPIA_PORT=${PORT}
OPENPOLYTOPIA_BIND_ADDRESS=${BIND_ADDRESS}
OPENPOLYTOPIA_DATABASE=${DB_PATH}
OPENPOLYTOPIA_TLS_CERTIFICATE=${TLS_PFX}
OPENPOLYTOPIA_TLS_PASSWORD=${tls_password}
EOF
  chown root:root "${tmp_env}"
  chmod 0600 "${tmp_env}"
  mv -f "${tmp_env}" "${ENV_FILE}"

  tmp_cert_env="$(mktemp "${CONFIG_DIR}/.cert-sync.env.XXXXXX")"
  TMP_FILES+=("${tmp_cert_env}")
  cat > "${tmp_cert_env}" <<EOF
DOMAIN=${DOMAIN}
CADDY_CERT_DIR=${CADDY_CERT_DIR}
EOF
  chown root:root "${tmp_cert_env}"
  chmod 0600 "${tmp_cert_env}"
  mv -f "${tmp_cert_env}" "${CERT_SYNC_ENV_FILE}"
}

install_cert_sync() {
  log "Installing ${CERT_SYNC_SCRIPT}"
  cat > "${CERT_SYNC_SCRIPT}" <<'EOF'
#!/usr/bin/env bash
# cspell:words acme cert-sync inkey mktemp openpolytopia passout pkcs12 pipefail sha256sum systemctl
set -euo pipefail
umask 027

readonly ENV_FILE="/etc/openpolytopia/env"
readonly CERT_SYNC_ENV_FILE="/etc/openpolytopia/cert-sync.env"
readonly CONFIG_DIR="/etc/openpolytopia"
readonly TLS_SHA_FILE="${CONFIG_DIR}/.tls.sha256"
readonly SERVICE_NAME="openpolytopia.service"
readonly SERVICE_GROUP="openpolytopia"
readonly CADDY_CERT_BASE="/var/lib/caddy/.local/share/caddy/certificates"

FORCE="false"
TMP_PFX=""
TMP_SHA=""

# With "set -e", an EXIT trap whose last command fails turns "exit 0" into "exit 1":
# keep these as "if", a bare "[[ ... ]] && rm" fails whenever there is nothing to remove.
cleanup() {
  if [[ -n "${TMP_PFX}" && -e "${TMP_PFX}" ]]; then
    rm -f "${TMP_PFX}"
  fi
  if [[ -n "${TMP_SHA}" && -e "${TMP_SHA}" ]]; then
    rm -f "${TMP_SHA}"
  fi
}
trap cleanup EXIT

log() {
  printf '[openpolytopia-cert-sync] %s\n' "$*"
}

die() {
  printf '[openpolytopia-cert-sync] ERROR: %s\n' "$*" >&2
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

while [[ $# -gt 0 ]]; do
  case "$1" in
    --force)
      FORCE="true"
      shift
      ;;
    -h|--help)
      printf 'Usage: %s [--force]\n' "$0"
      exit 0
      ;;
    *)
      die "Unknown option: $1"
      ;;
  esac
done

[[ "${EUID}" -eq 0 ]] || die "Must be run as root."

DOMAIN="${DOMAIN:-$(read_env_value "${CERT_SYNC_ENV_FILE}" "DOMAIN" || true)}"
CADDY_CERT_DIR="${CADDY_CERT_DIR:-$(read_env_value "${CERT_SYNC_ENV_FILE}" "CADDY_CERT_DIR" || true)}"
TLS_PFX="$(read_env_value "${ENV_FILE}" "OPENPOLYTOPIA_TLS_CERTIFICATE" || true)"
TLS_PASSWORD="$(read_env_value "${ENV_FILE}" "OPENPOLYTOPIA_TLS_PASSWORD" || true)"

[[ -n "${DOMAIN}" ]] || die "DOMAIN is not configured in ${CERT_SYNC_ENV_FILE}."
[[ -n "${TLS_PFX}" ]] || die "OPENPOLYTOPIA_TLS_CERTIFICATE is not configured in ${ENV_FILE}."
[[ -n "${TLS_PASSWORD}" ]] || die "OPENPOLYTOPIA_TLS_PASSWORD is not configured in ${ENV_FILE}."

CERT_FILE=""
if [[ -n "${CADDY_CERT_DIR}" ]]; then
  if [[ -f "${CADDY_CERT_DIR}/${DOMAIN}.crt" ]]; then
    CERT_FILE="${CADDY_CERT_DIR}/${DOMAIN}.crt"
  fi
elif [[ -d "${CADDY_CERT_BASE}" ]]; then
  CERT_FILE="$(find "${CADDY_CERT_BASE}" -type f -name "${DOMAIN}.crt" ! -path '*acme-staging*' 2>/dev/null | head -n 1 || true)"
  if [[ -z "${CERT_FILE}" ]]; then
    CERT_FILE="$(find "${CADDY_CERT_BASE}" -type f -name "${DOMAIN}.crt" 2>/dev/null | head -n 1 || true)"
  fi
fi

if [[ -z "${CERT_FILE}" || ! -f "${CERT_FILE}" ]]; then
  die "Caddy certificate for ${DOMAIN} not found."
fi

KEY_FILE="${CERT_FILE%.crt}.key"
[[ -f "${KEY_FILE}" ]] || die "Matching private key not found: ${KEY_FILE}"

NEW_SHA="$(openssl x509 -in "${CERT_FILE}" -noout -fingerprint -sha256 | sed 's/^.*=//')"
OLD_SHA=""
if [[ -f "${TLS_SHA_FILE}" ]]; then
  OLD_SHA="$(cat "${TLS_SHA_FILE}")"
fi

if [[ "${FORCE}" != "true" && -f "${TLS_PFX}" && "${NEW_SHA}" == "${OLD_SHA}" ]]; then
  log "Certificate fingerprint unchanged for ${DOMAIN}; skipping export."
  exit 0
fi

TMP_PFX="$(mktemp "${CONFIG_DIR}/.tls.pfx.XXXXXX")"
OPENPOLYTOPIA_PFX_PASS="${TLS_PASSWORD}" openssl pkcs12 -export \
  -inkey "${KEY_FILE}" \
  -in "${CERT_FILE}" \
  -out "${TMP_PFX}" \
  -passout env:OPENPOLYTOPIA_PFX_PASS

chown "root:${SERVICE_GROUP}" "${TMP_PFX}"
chmod 0640 "${TMP_PFX}"
mv -f "${TMP_PFX}" "${TLS_PFX}"
TMP_PFX=""

TMP_SHA="$(mktemp "${CONFIG_DIR}/.tls.sha256.XXXXXX")"
printf '%s\n' "${NEW_SHA}" > "${TMP_SHA}"
chown root:root "${TMP_SHA}"
chmod 0600 "${TMP_SHA}"
mv -f "${TMP_SHA}" "${TLS_SHA_FILE}"
TMP_SHA=""

log "Exported updated PFX certificate to ${TLS_PFX}"

if systemctl is-active --quiet "${SERVICE_NAME}"; then
  log "Restarting ${SERVICE_NAME} to load updated TLS certificate"
  systemctl restart "${SERVICE_NAME}"
fi
EOF
  chown root:root "${CERT_SYNC_SCRIPT}"
  chmod 0750 "${CERT_SYNC_SCRIPT}"

  log "Installing systemd units for certificate sync"
  cat > "/etc/systemd/system/${CERT_SYNC_SERVICE}" <<EOF
[Unit]
Description=Sync Caddy TLS certificate to PKCS#12 PFX for OpenPolytopia
After=network-online.target
Wants=network-online.target

[Service]
Type=oneshot
ExecStart=${CERT_SYNC_SCRIPT}
EOF
  chmod 0644 "/etc/systemd/system/${CERT_SYNC_SERVICE}"

  cat > "/etc/systemd/system/${CERT_SYNC_TIMER}" <<EOF
[Unit]
Description=Daily TLS certificate sync for OpenPolytopia

[Timer]
OnCalendar=daily
RandomizedDelaySec=1h
Persistent=true

[Install]
WantedBy=timers.target
EOF
  chmod 0644 "/etc/systemd/system/${CERT_SYNC_TIMER}"
}

install_service_unit() {
  log "Installing /etc/systemd/system/${SERVICE_NAME}"
  cat > "/etc/systemd/system/${SERVICE_NAME}" <<EOF
[Unit]
Description=OpenPolytopia Dedicated Game Server
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_GROUP}
WorkingDirectory=${DATA_DIR}
EnvironmentFile=${ENV_FILE}
ExecStart=${CURRENT_LINK}/OpenPolytopia.Server
KillSignal=SIGTERM
TimeoutStopSec=30
Restart=on-failure
RestartSec=5
UMask=0027

# Hardening and filesystem sandboxing
NoNewPrivileges=true
PrivateTmp=true
ProtectSystem=strict
ProtectHome=true
ReadWritePaths=${DATA_DIR}
ReadOnlyPaths=${INSTALL_ROOT} ${CONFIG_DIR}
ProtectKernelTunables=true
ProtectKernelModules=true
ProtectControlGroups=true
RestrictSUIDSGID=true
LockPersonality=true
RestrictRealtime=true
CapabilityBoundingSet=
AmbientCapabilities=
# MemoryDenyWriteExecute is intentionally omitted because the .NET CoreCLR JIT
# requires writable-then-executable memory mappings for runtime code generation.

[Install]
WantedBy=multi-user.target
EOF
  chmod 0644 "/etc/systemd/system/${SERVICE_NAME}"
}

backup_database() {
  local timestamp="$1"
  local backup_file="${BACKUP_DIR}/openpolytopia-${timestamp}.db"
  local backups=()
  local i delete_count old_backup

  if [[ ! -f "${DB_PATH}" ]]; then
    log "No existing database at ${DB_PATH}; skipping pre-deploy backup."
    return 0
  fi

  if command -v sqlite3 >/dev/null 2>&1; then
    log "Backing up SQLite database via sqlite3 .backup to ${backup_file}"
    sqlite3 "${DB_PATH}" ".backup '${backup_file}'"
  else
    log "sqlite3 not found; copying database files while server is stopped to ${backup_file}"
    cp -p "${DB_PATH}" "${backup_file}"
    if [[ -f "${DB_PATH}-wal" ]]; then
      cp -p "${DB_PATH}-wal" "${backup_file}-wal"
      chown "${SERVICE_USER}:${SERVICE_GROUP}" "${backup_file}-wal"
      chmod 0640 "${backup_file}-wal"
    fi
    if [[ -f "${DB_PATH}-shm" ]]; then
      cp -p "${DB_PATH}-shm" "${backup_file}-shm"
      chown "${SERVICE_USER}:${SERVICE_GROUP}" "${backup_file}-shm"
      chmod 0640 "${backup_file}-shm"
    fi
  fi

  chown "${SERVICE_USER}:${SERVICE_GROUP}" "${backup_file}"
  chmod 0640 "${backup_file}"

  mapfile -t backups < <(find "${BACKUP_DIR}" -maxdepth 1 -type f -name 'openpolytopia-*.db' | sort)
  if (( ${#backups[@]} > KEEP_BACKUPS )); then
    delete_count=$(( ${#backups[@]} - KEEP_BACKUPS ))
    for (( i = 0; i < delete_count; i++ )); do
      old_backup="${backups[i]}"
      log "Pruning old backup ${old_backup}"
      rm -f "${old_backup}" "${old_backup}-wal" "${old_backup}-shm"
    done
  fi
}

apply_selinux_context() {
  local release_dir="$1"
  if ! selinux_enabled; then
    return 0
  fi

  if command -v semanage >/dev/null 2>&1; then
    log "Registering persistent SELinux fcontext bin_t for ${RELEASES_DIR}"
    semanage fcontext -a -t bin_t "${RELEASES_DIR}(/.*)?" >/dev/null 2>&1 || \
      semanage fcontext -m -t bin_t "${RELEASES_DIR}(/.*)?" >/dev/null 2>&1 || \
      warn "Failed to register semanage fcontext for ${RELEASES_DIR}; continuing with chcon."
  fi

  if command -v chcon >/dev/null 2>&1; then
    log "Applying SELinux context bin_t to ${release_dir}"
    chcon -R -t bin_t "${release_dir}"
  fi
}

switch_release_and_prune() {
  local release_dir="$1"
  local active_real old_dir i delete_count
  local releases=()

  log "Atomically switching ${CURRENT_LINK} -> ${release_dir}"
  ln -sfn "${release_dir}" "${INSTALL_ROOT}/current.tmp"
  mv -Tf "${INSTALL_ROOT}/current.tmp" "${CURRENT_LINK}"

  active_real="$(readlink -f "${CURRENT_LINK}")"
  mapfile -t releases < <(find "${RELEASES_DIR}" -mindepth 1 -maxdepth 1 -type d -name '[0-9]*-[0-9]*' | sort)
  if (( ${#releases[@]} > KEEP_RELEASES )); then
    delete_count=$(( ${#releases[@]} - KEEP_RELEASES ))
    for (( i = 0; i < delete_count; i++ )); do
      old_dir="${releases[i]}"
      if [[ "$(readlink -f "${old_dir}")" == "${active_real}" ]]; then
        continue
      fi
      log "Pruning old release ${old_dir}"
      rm -rf "${old_dir}"
    done
  fi
}

configure_firewall() {
  if ! command -v firewall-cmd >/dev/null 2>&1; then
    return 0
  fi
  if ! systemctl is-active --quiet firewalld; then
    return 0
  fi
  if firewall-cmd --quiet --query-port="${PORT}/tcp"; then
    log "firewalld already allows ${PORT}/tcp"
    return 0
  fi
  log "Opening ${PORT}/tcp in firewalld"
  firewall-cmd --permanent --add-port="${PORT}/tcp"
  firewall-cmd --reload
}

verify_service() {
  local attempt listening=false
  for (( attempt = 1; attempt <= 10; attempt++ )); do
    if systemctl is-active --quiet "${SERVICE_NAME}"; then
      if command -v ss >/dev/null 2>&1; then
        if grep -Eq ":${PORT}$" < <(ss -ltnH | awk '{print $4}'); then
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
    warn "${SERVICE_NAME} failed to stay active. Recent logs:"
    journalctl -u "${SERVICE_NAME}" -n 50 --no-pager >&2 || true
    die "Deployment verification failed. Roll back with: sudo ${SCRIPT_DIR}/rollback-openpolytopia.sh"
  fi

  if [[ "${listening}" != "true" ]]; then
    warn "${SERVICE_NAME} is active, but TCP port ${PORT} was not detected listening yet. Recent logs:"
    journalctl -u "${SERVICE_NAME}" -n 50 --no-pager >&2 || true
    die "Socket verification failed. Roll back with: sudo ${SCRIPT_DIR}/rollback-openpolytopia.sh"
  fi

  log "Verified ${SERVICE_NAME} is active and listening on port ${PORT}."
}

main() {
  local timestamp release_dir prev_release=""

  parse_args "$@"
  validate_inputs

  timestamp="$(date -u +%Y%m%d-%H%M%S)"
  ensure_account_and_dirs

  if [[ -L "${CURRENT_LINK}" ]]; then
    prev_release="$(readlink -f "${CURRENT_LINK}" || true)"
  fi

  release_dir="$(build_and_stage_release "${timestamp}")"
  write_env_files
  install_cert_sync
  install_service_unit

  if systemctl is-active --quiet "${SERVICE_NAME}"; then
    log "Stopping ${SERVICE_NAME} gracefully (SIGTERM) before backup and release swap"
    systemctl stop "${SERVICE_NAME}"
  fi

  backup_database "${timestamp}"
  apply_selinux_context "${release_dir}"
  switch_release_and_prune "${release_dir}"
  configure_firewall

  log "Reloading systemd and enabling ${SERVICE_NAME} and ${CERT_SYNC_TIMER}"
  systemctl daemon-reload
  systemctl enable "${SERVICE_NAME}" "${CERT_SYNC_TIMER}"
  systemctl start "${CERT_SYNC_TIMER}"

  if "${CERT_SYNC_SCRIPT}"; then
    log "TLS certificate synced successfully."
  else
    warn "Initial Caddy TLS sync did not complete (certificate may not be issued yet)."
  fi

  if [[ -f "${TLS_PFX}" ]] || is_loopback_address "${BIND_ADDRESS}"; then
    log "Starting ${SERVICE_NAME}"
    systemctl restart "${SERVICE_NAME}"
    verify_service
  else
    warn "No TLS certificate at ${TLS_PFX} and bind address ${BIND_ADDRESS} is non-loopback."
    warn "Skipping ${SERVICE_NAME} start because the server refuses remote plaintext connections."
    warn "Once Caddy issues the certificate for ${DOMAIN}, run:"
    warn "  sudo ${CERT_SYNC_SCRIPT} && sudo systemctl start ${SERVICE_NAME}"
  fi

  log "Deployment complete: ${release_dir}"
  if [[ -n "${prev_release}" ]]; then
    log "Previous release: ${prev_release} (rollback: sudo ${SCRIPT_DIR}/rollback-openpolytopia.sh)"
  fi
}

main "$@"
