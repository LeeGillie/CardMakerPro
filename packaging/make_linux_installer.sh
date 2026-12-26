#!/bin/sh
# Turns a Linux release zip into one file that installs itself:
#
#   packaging/make_linux_installer.sh dist/CardMakerPro-0.1.1-linux-x64.zip
#
# makes CardMakerPro-0.1.1-linux-x64-Setup.run beside it: packaging/linux-setup.sh with the program
# attached to its end.
set -e
zip=$1
here=$(cd "$(dirname "$0")" && pwd)
out="${zip%.zip}-Setup.run"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
unzip -q "$zip" -d "$work"
tar -C "$work" -czf "$work/payload.tgz" CardMakerPro
tr -d '\r' < "$here/linux-setup.sh" > "$out"
cat "$work/payload.tgz" >> "$out"
chmod 755 "$out"
ls -l "$out"
