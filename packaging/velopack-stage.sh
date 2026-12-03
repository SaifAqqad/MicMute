#!/usr/bin/env bash
# Copies this version's Velopack files and the update feed from velopack/ to velopack-upload/,
# leaving out the previous release's package that `vpk download` fetched for delta updates.
#   packaging/velopack-stage.sh linux
set -euo pipefail
channel="$1"
mkdir -p velopack-upload
jq -r '.[].RelativeFileName' "velopack/assets.$channel.json" | while read -r file; do
  cp "velopack/$file" velopack-upload/
done
cp "velopack/releases.$channel.json" velopack-upload/
cp velopack/RELEASES-"$channel" velopack-upload/ 2>/dev/null || true
ls -la velopack-upload
