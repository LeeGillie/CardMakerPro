#!/bin/sh
# Turns a Mac release zip into a disk image with the usual "drag this into Applications" window:
#
#   packaging/make_dmg.sh dist/CardMakerPro-0.1.1-osx-arm64.zip
#
# Needs a Mac. The whole folder goes into Applications, not only the .app, so that the examples and
# the guide stay beside the program and the in-place updater keeps working as it does for the zip.
set -e
zip=$1
out="${zip%.zip}.dmg"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
ditto -x -k "$zip" "$work"
mv "$work/CardMakerPro" "$work/Card Maker Pro"
mkdir "$work/image"
mv "$work/Card Maker Pro" "$work/image/"
ln -s /Applications "$work/image/Applications"
cat > "$work/image/Drag the folder onto Applications.txt" <<'TXT'
1. Drag the "Card Maker Pro" folder onto "Applications".
2. Open Applications, then Card Maker Pro, and double-click CardMakerPro.
   It is in Launchpad too. To keep it handy, drag it to the Dock.

The first time, macOS says it cannot check the program, because it is free and not signed.
Open System Settings > Privacy & Security, scroll down, and click "Open Anyway".
TXT
rm -f "$out"
hdiutil create -quiet -volname "Card Maker Pro" -srcfolder "$work/image" -fs HFS+ -format UDZO "$out"
ls -l "$out"
