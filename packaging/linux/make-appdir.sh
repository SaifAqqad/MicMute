#!/usr/bin/env bash
# Builds the AppDir that `vpk pack` turns into the AppImage, so it carries the same menu entry,
# AppStream metainfo and icons as the deb/rpm. vpk uses a pack directory ending in .AppDir as is,
# adding only its updater to usr/bin; the update packages hold the whole AppImage, so these files
# stay after MicMute updates itself.
#   packaging/linux/make-appdir.sh <publish dir> <version> <output dir>  -> <output dir>/MicMute.AppDir
set -euo pipefail
publish="$1"
version="$2"
appdir="$3/MicMute.AppDir"
id=io.github.SaifAqqad.MicMute
here="$(dirname "$(readlink -f "$0")")"

rm -rf "$appdir"
mkdir -p "$appdir/usr/bin" "$appdir/usr/share/applications" "$appdir/usr/share/metainfo" "$appdir/usr/share/icons"
cp -a "$publish/." "$appdir/usr/bin/"
cp -a "$here/icons" "$appdir/usr/share/icons/hicolor"
# Lists this version first: software centres show the newest release as the app's version.
sed "/<releases>/a \    <release version=\"$version\" date=\"$(date -u +%F)\" />" \
  "$here/$id.metainfo.xml" > "$appdir/usr/share/metainfo/$id.metainfo.xml"

# The deb/rpm entry with the binary's own name, which AppImage managers swap for the AppImage's
# path, plus the version they show.
sed -e "/^\[Desktop Entry\]$/a X-AppImage-Version=$version" -e 's/^Exec=micmute\b/Exec=MicMute/' \
  "$here/$id.desktop" > "$appdir/usr/share/applications/$id.desktop"
cp "$appdir/usr/share/applications/$id.desktop" "$appdir/$id.desktop"

cp "$here/icons/256x256/apps/$id.png" "$appdir/$id.png"
cp "$here/icons/256x256/apps/$id.png" "$appdir/.DirIcon"
cp "$here/AppRun" "$appdir/AppRun"
chmod +x "$appdir/AppRun"
