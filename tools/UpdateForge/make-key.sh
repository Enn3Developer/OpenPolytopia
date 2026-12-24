#!/usr/bin/env bash
# cspell:words ecparam genkey nocrypt noout pkcs pkey pubout topk umask
#
# Makes the key that signs the updates of the game. Whoever owns the repository runs this once:
#
#   tools/UpdateForge/make-key.sh [--keep <file>]
#
# The private half goes straight to GitHub, as a secret of the repository: it's never on the screen, and never on the disk. The
# public half is written into the repository, and from there into the game. With --keep there is a copy of the private half too,
# for a password manager: GitHub doesn't show it again to anybody.
#
# Run a second time it makes another key next to the first one. From then on the releases are signed with both, so that the games
# out there still believe them, and learn about the new one.
set -euo pipefail

repository="Enn3Developer/OpenPolytopia"
secret="UPDATE_SIGNING_KEY"
keys="$(cd "$(dirname "$0")/../.." && pwd)/OpenPolytopia.Updates/Keys"

keep=""
if [[ "${1:-}" == "--keep" ]]; then
  keep="${2:?--keep needs the name of a file}"
  if [[ -e "${keep}" ]]; then
    echo "${keep} is there already, and it may be a key: nothing was done." >&2
    exit 1
  fi
fi

for tool in openssl gh; do
  if ! command -v "${tool}" > /dev/null; then
    echo "This needs ${tool}, and it isn't installed." >&2
    exit 1
  fi
done
if ! secrets="$(gh secret list --repo "${repository}")"; then
  echo "GitHub doesn't show the secrets of ${repository}. Log in with 'gh auth login' as somebody who may change them." >&2
  exit 1
fi

if grep -q "^${secret}_NEXT\b" <<< "${secrets}"; then
  echo "There are two keys already. When everybody has a version that knows the second one, make it the only one: see OpenPolytopia.Updates/Keys/README.md." >&2
  exit 1
fi
if grep -q "^${secret}\b" <<< "${secrets}"; then
  secret="${secret}_NEXT"
  echo "There is a key already: this one goes next to it."
fi

private="$(openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt)"
public="$(printf '%s\n' "${private}" | openssl pkey -pubout)"
if [[ "${public}" != "-----BEGIN PUBLIC KEY-----"* ]]; then
  echo "openssl has made something that isn't a key: nothing was done." >&2
  exit 1
fi
if [[ -n "${keep}" ]]; then
  (umask 077 && printf '%s\n' "${private}" > "${keep}")
fi
printf '%s\n' "${private}" | gh secret set "${secret}" --repo "${repository}"
unset private

file="${keys}/$(date +%Y-%m-%d).pem"
printf '%s\n' "${public}" > "${file}"

echo
echo "Done. ${secret} is a secret of ${repository}, and the public half is in ${file#"${keys%/*/*}/"}."
echo "Commit that file: the next release is the first one that can be installed by the game itself."
if [[ -n "${keep}" ]]; then
  echo "Put ${keep} into your password manager, and delete it."
else
  echo "GitHub doesn't show the secret again. If it ever gets lost, everybody has to download the game once more by hand."
fi
