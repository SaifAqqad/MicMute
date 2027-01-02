#!/bin/sh
# Installs the latest MicMute on Linux: https://micmute.app/docs/install/#install-script
#
#   curl -fsSL https://micmute.app/install.sh | sh
#
# Debian, Ubuntu, Fedora, RHEL and openSUSE get the .deb or .rpm, installed with sudo. Every other
# distribution gets the AppImage in ~/.local/bin, with an app menu entry and no sudo. To get the
# AppImage anywhere:
#
#   curl -fsSL https://micmute.app/install.sh | sh -s -- --appimage
#
# Run it again to update. It doesn't add a package repository.
set -eu

releases=https://github.com/SaifAqqad/MicMute/releases
id=io.github.SaifAqqad.MicMute

say() { printf '%s\n' "$*"; }
die() { printf 'MicMute: %s\n' "$*" >&2; exit 1; }
has() { command -v "$1" >/dev/null 2>&1; }

as_root() {
  if [ "$(id -u)" -eq 0 ]; then "$@"; else sudo "$@"; fi
}

# download <file name>: from the release $tag into $tmp
download() {
  say "Downloading $1"
  curl -fL --proto '=https' --retry 3 --progress-bar -o "$tmp/$1" "$releases/download/$tag/$1" ||
    die "couldn't download $1. Get it from $releases"
}

# Which download suits this system: deb, dnf, zypper or appimage
pick() {
  # Image-based systems (Silverblue, Bazzite...) have dnf, but it can't install into the running system
  if [ -e /run/ostree-booted ]; then
    echo appimage
  elif [ "$(id -u)" -ne 0 ] && ! has sudo; then
    echo appimage
  elif has apt-get && has dpkg; then
    echo deb
  elif has dnf; then
    echo dnf
  elif has zypper; then
    echo zypper
  else
    echo appimage
  fi
}

install_appimage() {
  file=SaifAqqad.MicMute.AppImage
  bin="$HOME/.local/bin"
  share="${XDG_DATA_HOME:-$HOME/.local/share}"
  download "$file"
  chmod 755 "$tmp/$file"
  (cd "$tmp" && "./$file" --appimage-extract >/dev/null) || die "couldn't unpack the AppImage"

  mkdir -p "$bin" "$share/applications" "$share/icons/hicolor"
  # Copied beside the old one and moved over it, so a running MicMute keeps its file
  cp "$tmp/$file" "$bin/.micmute.new"
  mv -f "$bin/.micmute.new" "$bin/micmute"
  cp -R "$tmp/squashfs-root/usr/share/icons/hicolor/." "$share/icons/hicolor/"
  # The full path, because the desktop may not have ~/.local/bin in its PATH
  while IFS= read -r line; do
    case "$line" in
      "Exec=MicMute"*) printf 'Exec="%s"%s\n' "$bin/micmute" "${line#Exec=MicMute}" ;;
      *) printf '%s\n' "$line" ;;
    esac
  done <"$tmp/squashfs-root/$id.desktop" >"$share/applications/$id.desktop"
  if has update-desktop-database; then
    update-desktop-database -q "$share/applications" || true
  fi

  has fusermount3 || has fusermount ||
    say "AppImages need FUSE to run. Install your distribution's fuse3 package first."
  case ":$PATH:" in
    *":$bin:"*) ;;
    *) say "$bin isn't in your PATH. Add it to use the micmute command." ;;
  esac
}

# Everything runs from here, called on the last line, so a download cut short runs nothing
main() {
  kind=
  case "${1:-}" in
    '') ;;
    --appimage) kind=appimage ;;
    *) die "unknown option $1 (the only one is --appimage)" ;;
  esac

  [ "$(uname -s)" = Linux ] || die "this script is for Linux. See https://micmute.app/download/"
  [ "$(uname -m)" = x86_64 ] || die "MicMute for Linux needs a 64-bit x86 computer"
  [ -e /lib64/ld-linux-x86-64.so.2 ] || die "MicMute needs a distribution that uses glibc"
  glibc=$(getconf GNU_LIBC_VERSION 2>/dev/null) || glibc=
  glibc=${glibc#glibc }
  case "$glibc" in
    2.[0-9] | 2.[0-9].* | 2.[12][0-9]* | 2.3[0-7]*)
      die "MicMute needs glibc 2.38 or later (Ubuntu 24.04, Debian 13, RHEL 10), and this system has $glibc"
      ;;
  esac
  has curl || die "curl is needed to download MicMute"

  # releases/latest redirects to releases/tag/v<version>
  latest=$(curl -fsSLI --proto '=https' --retry 3 -o /dev/null -w '%{url_effective}' "$releases/latest") ||
    die "couldn't reach GitHub"
  tag=${latest##*/}
  version=${tag#v}
  case "$version" in
    [0-9]*.[0-9]*) ;;
    *) die "couldn't find the latest version. See $releases" ;;
  esac

  tmp=$(mktemp -d)
  trap 'rm -rf "${tmp:?}"' EXIT
  trap 'exit 130' INT TERM
  chmod 755 "$tmp" # apt reads the package as its own user

  kind=${kind:-$(pick)}
  say "Installing MicMute $version"
  # Package managers get no input: when this script is piped to sh, stdin is the script
  case "$kind" in
    deb)
      file="micmute_${version}_amd64.deb"
      download "$file"
      as_root apt-get install -y "$tmp/$file" </dev/null || {
        say "Trying again with a fresh package list"
        as_root apt-get update </dev/null
        as_root apt-get install -y "$tmp/$file" </dev/null
      }
      ;;
    dnf)
      file="micmute-$version-1.x86_64.rpm"
      download "$file"
      as_root dnf install -y "$tmp/$file" </dev/null
      ;;
    zypper)
      file="micmute-$version-1.x86_64.rpm"
      download "$file"
      as_root zypper --non-interactive install --allow-unsigned-rpm "$tmp/$file" </dev/null
      ;;
    appimage) install_appimage ;;
  esac

  say ""
  say "MicMute $version is installed. Open it from your app menu, or run: micmute"
  say "If it was already running, quit it and open it again."
  say "On Wayland, read https://micmute.app/docs/linux/ next."
}

main "$@"
