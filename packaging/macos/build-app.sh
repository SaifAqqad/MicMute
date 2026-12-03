#!/usr/bin/env bash
# Builds MicMute.app from a NativeAOT publish folder and ad-hoc signs it (no paid certificate).
#   packaging/macos/build-app.sh publish/osx-arm64 2.0.0 out/
set -euo pipefail
src="$1"; version="$2"; out="${3:-out}"
app="$out/MicMute.app"
rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp -R "$src"/. "$app/Contents/MacOS/"
sed "s/\${VERSION}/$version/g" "$(dirname "$0")/Info.plist" > "$app/Contents/Info.plist"
if command -v iconutil >/dev/null && [ -d "$(dirname "$0")/MicMute.iconset" ]; then
  iconutil -c icns "$(dirname "$0")/MicMute.iconset" -o "$app/Contents/Resources/MicMute.icns"
fi
# Ad-hoc signature: required on Apple Silicon. Permissions reset after updates because of it.
codesign --force --deep --sign - "$app"
echo "Built $app"
