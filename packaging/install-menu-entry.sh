#!/bin/sh
# Adds Card Maker Pro to your desktop's application menu, for your user only. Nothing needs root.
#
#   ./install-menu-entry.sh            add it (run again after moving this folder)
#   ./install-menu-entry.sh --remove   take it out again
#
# The program runs perfectly well without this; it only saves opening a terminal.

set -e
here=$(cd "$(dirname "$0")" && pwd)
apps="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
mime="${XDG_DATA_HOME:-$HOME/.local/share}/mime"
entry="$apps/card-maker-pro.desktop"

if [ "$1" = "--remove" ]; then
    rm -f "$entry" "$mime/packages/card-maker-pro.xml"
    command -v update-mime-database >/dev/null 2>&1 && update-mime-database "$mime" >/dev/null 2>&1 || true
    echo "Removed $entry"
    exit 0
fi

if [ ! -x "$here/CardMakerPro" ]; then
    echo "CardMakerPro was not found next to this script ($here)." >&2
    exit 1
fi

mkdir -p "$apps"
cat > "$entry" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Card Maker Pro
GenericName=Laser card designer
Comment=Design photo-quality cards for the WeCreat Lumos Ultra, six at a time
Exec="$here/CardMakerPro" %f
MimeType=application/x-cardtray;
Icon=$here/card-maker-pro.png
Terminal=false
Categories=Graphics;Engineering;
DESKTOP
chmod 644 "$entry"
# .cardtray files open with the program. (They are PNG pictures inside, hence the parent type.)
mkdir -p "$mime/packages"
cat > "$mime/packages/card-maker-pro.xml" <<'MIME'
<?xml version="1.0" encoding="UTF-8"?>
<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
  <mime-type type="application/x-cardtray"><comment>Card Maker Pro tray</comment><sub-class-of type="image/png"/><glob pattern="*.cardtray" weight="80"/></mime-type>
</mime-info>
MIME
command -v update-mime-database >/dev/null 2>&1 && update-mime-database "$mime" >/dev/null 2>&1 || true
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$apps" >/dev/null 2>&1 || true

echo "Card Maker Pro is now in your application menu."
echo "If you move this folder, run this script again from its new place."
