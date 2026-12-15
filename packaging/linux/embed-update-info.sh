#!/usr/bin/env bash
# Writes AppImage update information into the .upd_info section of a type 2 AppImage runtime (or of
# a built AppImage), where AppImageUpdate, Gear Lever and other AppImage tools read it. Run on the
# runtime that `vpk pack` prepends, before packing: the AppImage then carries it both as a download
# and inside Velopack's update packages, so it survives MicMute updating itself.
#   packaging/linux/embed-update-info.sh <runtime or AppImage> <update information>
# e.g. 'gh-releases-zsync|SaifAqqad|MicMute|latest|SaifAqqad.MicMute.AppImage.zsync'
set -euo pipefail
file="$1"
info="$2"

# readelf -SW prints one line per section: [Nr] Name Type Address Offset Size ...
read -r offset size < <(readelf -SW "$file" | sed -n 's/^ *\[ *[0-9]*\] //p' |
  awk '$1 == ".upd_info" { print $4, $5 }') || true
if [ -z "${offset:-}" ]; then
  echo "$file has no .upd_info section" >&2
  exit 1
fi
offset=$((16#$offset))
size=$((16#$size))
if [ "${#info}" -ge "$size" ]; then
  echo "Update information is ${#info} bytes; .upd_info holds $((size - 1))" >&2
  exit 1
fi

# Zero-fill the whole section first, so a shorter string leaves no tail of an older one.
dd if=/dev/zero of="$file" bs=1 seek="$offset" count="$size" conv=notrunc status=none
printf '%s' "$info" | dd of="$file" bs=1 seek="$offset" conv=notrunc status=none
echo "Update information in $file: $info"
