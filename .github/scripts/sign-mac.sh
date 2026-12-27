#!/usr/bin/env bash
# cspell:words codesign dylib vvv
# sign-mac.sh <app> -> signs a game for macOS, or it wouldn't even start there. There is no name of a developer in it.
set -euo pipefail

app="$1"
entitlements="$(dirname "${BASH_SOURCE[0]}")/entitlements.plist"

# From the inside out: a signature is also about everything that is in it.
find "${app}/Contents" -type f \( -name "*.dylib" -o -name "*.so" \) -exec codesign --force --sign - {} +
codesign --force --deep --sign - --entitlements "${entitlements}" "${app}"

codesign -vvv --deep --strict "${app}"
# .NET writes the code of the game while it runs, and macOS stops whoever does that without saying so.
signed="$(codesign -d --entitlements - "${app}" 2>&1)"
grep -q "com.apple.security.cs.allow-jit" <<< "${signed}" || { echo "::error::${app} may not run any code of .NET"; exit 1; }
