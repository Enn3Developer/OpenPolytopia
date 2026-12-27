<!-- cspell:words bin_t cert-sync chcon coreclr dotnet fcontext firewalld HHMMSS journalctl ltnp nologin oneshot openpolytopia passout pkcs12 policycoreutils posix restorecon rhel semanage selinux sidecars sigint sigterm sqlite3 symlink systemctl systemd YYYYMMDD -->
# OpenPolytopia Server Deployment (RHEL / EL10)

Production deployment, rollback, and operations runbook for `OpenPolytopia.Server` on a RHEL / Enterprise Linux 10 VPS using systemd, SELinux, `firewalld`, SQLite WAL, and Caddy TLS certificates.

## Prerequisites

- Root access (`sudo`) on a Linux host running `systemd`
- `.NET 10` runtime installed (or deploy with `--self-contained`)
- `openssl` for PKCS#12 (`.pfx`) export
- Caddy managing Let's Encrypt certificates for your server hostname
- Optional: `sqlite3` (recommended for single-file `.backup` snapshots; falls back to stopped file copies including `-wal` and `-shm`)
- Optional: `policycoreutils-python-utils` (`semanage`) on SELinux-enforcing hosts

## Directory layout

| Path | Owner / Mode | Purpose |
| --- | --- | --- |
| `/opt/openpolytopia/releases/<YYYYMMDD-HHMMSS>` | `root:openpolytopia` `0750` | Immutable versioned server releases (default keeps newest 5) |
| `/opt/openpolytopia/current` | symlink | Atomically switched pointer to the active release |
| `/var/lib/openpolytopia/openpolytopia.db` | `openpolytopia:openpolytopia` | Persistent SQLite WAL database (`-wal`/`-shm` sidecars) |
| `/var/lib/openpolytopia/backups/` | `openpolytopia:openpolytopia` `0750` | Pre-deploy and pre-rollback backups (default keeps newest 14) |
| `/etc/openpolytopia/env` | `root:root` `0600` | Server environment file (password preserved on upgrades) |
| `/etc/openpolytopia/cert-sync.env` | `root:root` `0600` | Domain and Caddy certificate directory for cert sync |
| `/etc/openpolytopia/tls.pfx` | `root:openpolytopia` `0640` | PKCS#12 TLS certificate with private key |
| `/etc/openpolytopia/.tls.sha256` | `root:root` `0600` | SHA-256 fingerprint of the last exported certificate |
| `/usr/local/bin/openpolytopia-cert-sync.sh` | `root:root` `0750` | Caddy-to-PFX certificate sync script |
| `/etc/systemd/system/openpolytopia.service` | `root:root` `0644` | Hardened game server unit |
| `/etc/systemd/system/openpolytopia-cert-sync.service` | `root:root` `0644` | Oneshot certificate sync unit |
| `/etc/systemd/system/openpolytopia-cert-sync.timer` | `root:root` `0644` | Daily timer (`RandomizedDelaySec=1h`, `Persistent=true`) |

## Environment variables

The server reads these variables from `/etc/openpolytopia/env`:

- `OPENPOLYTOPIA_PORT` — TCP port (default `6969`, preserved across upgrades)
- `OPENPOLYTOPIA_BIND_ADDRESS` — listen address (default `0.0.0.0`, preserved across upgrades)
- `OPENPOLYTOPIA_DATABASE` — absolute path to SQLite DB (`/var/lib/openpolytopia/openpolytopia.db`)
- `OPENPOLYTOPIA_TLS_CERTIFICATE` — path to PKCS#12 PFX file (`/etc/openpolytopia/tls.pfx`)
- `OPENPOLYTOPIA_TLS_PASSWORD` — PFX password (auto-generated on first install, preserved across upgrades)
- `OPENPOLYTOPIA_MAX_PLAYERS` — how many people can play at the same time (default 2000, preserved across upgrades). Everybody after them hears that the server is busy

Non-loopback bindings require a valid TLS certificate with a private key; the server refuses remote plaintext connections.

## Initial deployment and upgrades

Publish and deploy directly from a checked-out repository:

```bash
sudo ./deploy/setup-openpolytopia.sh --domain play.example.com
```

Deploy a self-contained `linux-x64` build (no `.NET` runtime required on the host):

```bash
sudo ./deploy/setup-openpolytopia.sh --domain play.example.com --self-contained true
```

Deploy from pre-published CI artifacts:

```bash
sudo ./deploy/setup-openpolytopia.sh --domain play.example.com --publish-dir ./artifacts/server
```

On upgrades, `--domain`, `--port`, `--bind-address` and `--max-players` are optional: whatever isn't given stays as it is in `/etc/openpolytopia`. `OPENPOLYTOPIA_TLS_PASSWORD` is preserved in `/etc/openpolytopia/env`, the running service is stopped before backing up the database, SELinux labels are applied, `/opt/openpolytopia/current` is flipped atomically, old releases/backups are pruned, and the service socket is verified: the server gets up to a minute to read its matches before it listens.

If Caddy has not issued the certificate yet during the first install, the script installs all units, enables the daily timer, prints a warning, and leaves `openpolytopia.service` stopped. Once Caddy issues the certificate:

```bash
sudo /usr/local/bin/openpolytopia-cert-sync.sh && sudo systemctl start openpolytopia.service
```

Players get there from the first screen of the game: **New profile**, then **+ Add Server**, then the domain. The port is only
needed when it is not 6969 and the domain has no `_openpolytopia._tcp` SRV record that says it.

## Rollback and database restore

List available releases and backups:

```bash
sudo ./deploy/rollback-openpolytopia.sh --list
```

Roll back to the previous release (keeping the current database):

```bash
sudo ./deploy/rollback-openpolytopia.sh
```

Roll back to a specific release non-interactively and restore the latest backup:

```bash
sudo ./deploy/rollback-openpolytopia.sh --release 20261220-120000 --restore-latest-db --yes
```

Restore an explicit backup file:

```bash
sudo ./deploy/rollback-openpolytopia.sh --restore-db /var/lib/openpolytopia/backups/openpolytopia-20261220-120000.db
```

**Going back from 0.2 to 0.1** needs the old database too: 0.2 upgrades it on its first start, and 0.1 doesn't start on
an upgraded one. Restore the backup that the setup made right before the update, with `--restore-latest-db`, or with
`--restore-db` and the right file from `--list` if anything was deployed again since. Whatever was played after the
update is lost.

**Going back to 0.3** from anything newer needs the old database, for the same reason: the first start after the update gives
every lobby and every match a row of its own, and 0.3 doesn't start on a database like that.

**Going back from 0.3 to 0.2** is better done with the old database too. The schema is the same, so 0.2 does start on a
database that 0.3 has used, but it takes every mycelium for an ice bank and can't read the replays that 0.3 records.

When restoring a database, `rollback-openpolytopia.sh`:

1. Stops `openpolytopia.service`.
2. Takes a `pre-rollback-<timestamp>.db` safety backup of the current database.
3. Removes stale `openpolytopia.db-wal` and `openpolytopia.db-shm` sidecars before restoring so SQLite never replays mismatched WAL frames.
4. Restores ownership (`openpolytopia:openpolytopia`) and mode (`0640`), flips `/opt/openpolytopia/current` atomically, starts the service, and verifies the TCP socket.

## TLS certificate sync

`openpolytopia-cert-sync.sh` locates Caddy's certificate and key under `/var/lib/caddy/.local/share/caddy/certificates/` (or `--caddy-cert-dir` / `CADDY_CERT_DIR`), compares the SHA-256 fingerprint against `/etc/openpolytopia/.tls.sha256`, and skips re-export/restart when unchanged.

Force a re-export manually:

```bash
sudo /usr/local/bin/openpolytopia-cert-sync.sh --force
```

Inspect timer status and sync logs:

```bash
systemctl status openpolytopia-cert-sync.timer
journalctl -u openpolytopia-cert-sync.service -n 50 --no-pager
```

The PFX password is passed to `openssl pkcs12` through an environment variable (`-passout env:...`) rather than on the command line.

## Operations, logs, and security

- **Status & socket check**:
  ```bash
  systemctl status openpolytopia.service
  ss -ltnp | grep ':6969'
  ```
- **Logs**:
  ```bash
  journalctl -u openpolytopia.service -f
  ```
- **Graceful shutdown (`SIGTERM`)**:
  `openpolytopia.service` sends `KillSignal=SIGTERM` with `TimeoutStopSec=30`. `OpenPolytopia.Server/Program.cs` handles `SIGTERM` (via `PosixSignalRegistration`), `SIGINT`, and `ProcessExit` to stop accepting new connections, drain active requests, and close the SQLite WAL database cleanly.
- **SELinux**:
  On SELinux-enforcing hosts, `setup-openpolytopia.sh` applies `bin_t` to each release directory via `chcon` and registers `/opt/openpolytopia/releases(/.*)?` via `semanage fcontext` when available so `restorecon` preserves labels.
- **Firewall (`firewalld`)**:
  When `firewalld` is active, `${PORT}/tcp` is added permanently and reloaded automatically. Verify with `sudo firewall-cmd --list-ports`.
- **Systemd hardening**:
  The unit runs as unprivileged user `openpolytopia` with `/sbin/nologin`, `NoNewPrivileges`, `PrivateTmp`, `ProtectSystem=strict`, `ProtectHome`, empty capability sets, and write access restricted strictly to `/var/lib/openpolytopia`. `MemoryDenyWriteExecute` is intentionally omitted because the .NET CoreCLR JIT requires writable-then-executable memory mappings.
