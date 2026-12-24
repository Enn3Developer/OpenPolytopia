#!/usr/bin/env bash
# cspell:words ecparam genkey nocrypt noout pkcs pkey pubout topk umask
#
# Makes the key that signs the updates of the game. Whoever owns the repository runs this once:
#
#   tools/UpdateForge/make-key.sh [--keep <file>]
#
# The private half goes straight to GitHub, as a secret of the environment "release": it's never on the screen, and never on the
# disk. Only what runs for the main branch or for the tag of a version gets to see it, so that nobody can read it with a workflow
# of their own on a branch of their own. The public half is written into the repository, and from there into the game. With --keep
# there is a copy of the private half too, for a password manager: GitHub doesn't show it again to anybody.
#
# Run a second time it makes another key next to the first one. From then on the releases are signed with both, so that the games
# out there still believe them, and learn about the new one.
set -euo pipefail

repository="Enn3Developer/OpenPolytopia"
environment="release"
branch="master"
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
if ! environments="$(gh api "repos/${repository}/environments" --jq '.environments[].name')"; then
  echo "GitHub doesn't show the environments of ${repository}. Log in with 'gh auth login' as somebody who may change them." >&2
  exit 1
fi
if ! grep -qx "${environment}" <<< "${environments}"; then
  gh api --silent --method PUT "repos/${repository}/environments/${environment}" --input - \
    <<< '{"deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}'
  gh api --silent --method POST "repos/${repository}/environments/${environment}/deployment-branch-policies" -f name='v*' -f type=tag
  gh api --silent --method POST "repos/${repository}/environments/${environment}/deployment-branch-policies" -f name="${branch}" -f type=branch
fi
secrets="$(gh secret list --repo "${repository}" --env "${environment}")"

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
# The public half first: one that nobody has the other half of does no harm, and a secret that nobody believes stops the releases.
day="$(date +%Y-%m-%d)"
file="${keys}/${day}.pem"
for ((number = 2; ; number++)); do
  # Two keys on the same day are two keys.
  if (set -o noclobber && printf '%s\n' "${public}" > "${file}") 2> /dev/null; then break; fi
  if [[ ! -e "${file}" ]]; then
    echo "${file} can't be written: nothing was done." >&2
    exit 1
  fi
  file="${keys}/${day}-${number}.pem"
done
if ! printf '%s\n' "${private}" | gh secret set "${secret}" --repo "${repository}" --env "${environment}"; then
  rm "${file}" ${keep:+"${keep}"}
  echo "GitHub didn't take the secret: nothing was done." >&2
  exit 1
fi
unset private

echo
echo "Done. ${secret} is a secret of ${repository}, in the environment ${environment}, and the public half is in ${file#"${keys%/*/*}/"}."
echo "Commit that file: the next release is the first one that can be installed by the game itself."
if [[ -n "${keep}" ]]; then
  echo "Put ${keep} into your password manager, and delete it."
else
  echo "GitHub doesn't show the secret again. If it ever gets lost, everybody has to download the game once more by hand."
fi
