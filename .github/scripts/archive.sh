#!/usr/bin/env bash
# cspell:words czf rsrc
# archive.sh <folder> <name> -> puts everything into one file, the way people on that system expect it: name.tar.gz for Linux, name.zip for
# everybody else. An application of macOS goes in as a whole, and keeps what only macOS knows about its files.
set -euo pipefail

folder="$1"
name="${PWD}/$2"
mkdir -p "$(dirname "${name}")"

if [[ "$(basename "${name}")" == *-linux-* ]]; then
  archive="${name}.tar.gz"
  tar -czf "${archive}" -C "${folder}" .
elif [[ "${folder}" == *.app ]]; then
  archive="${name}.zip"
  ditto -c -k --sequesterRsrc --keepParent "${folder}" "${archive}"
  contents="$(unzip -Z1 "${archive}")"
  grep -q "^$(basename "${folder}")/Contents/Info.plist$" <<< "${contents}"
else
  archive="${name}.zip"
  (cd "${folder}" && zip -qr "${archive}" .)
fi
test -s "${archive}"
ls -lh "${archive}"
