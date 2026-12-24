#!/usr/bin/env bash
# cspell:words APPL codesign LSUI urandom
# Makes an application of macOS out of the stand-in, to see what the system lets a game do to itself without exporting one:
#
#   tools/UpdateForge/StandIn/make-app.sh /tmp/StandIn.app
#   dotnet run --project tools/UpdateForge -- rehearse /tmp/StandIn.app
set -euo pipefail

app="${1:?where?}"
here="$(cd "$(dirname "$0")" && pwd)"
arch="$(uname -m)"
rm -rf "${app}"
mkdir -p "${app}/Contents/MacOS" "${app}/Contents/Resources/data"
dotnet publish "${here}/StandIn.csproj" -c Release -r "osx-${arch/x86_64/x64}" --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "${app}/Contents/MacOS"
rm -f "${app}/Contents/MacOS/"*.pdb
head -c 3000000 /dev/urandom > "${app}/Contents/Resources/data/music.pck"
cat > "${app}/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleExecutable</key><string>StandIn</string>
  <key>CFBundleIdentifier</key><string>com.openpolytopia.updater-test</string>
  <key>CFBundleName</key><string>StandIn</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.0</string>
  <key>LSUIElement</key><true/>
</dict>
</plist>
PLIST
dotnet run --project "${here}/.." -- card "${app}" --version 1.0.0 --platform macos --program Contents/MacOS/StandIn
codesign --force --sign - "${app}"
