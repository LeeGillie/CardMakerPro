#!/bin/sh
# Installs Card Maker Pro for your user only: the program, an entry in the application menu, and a
# shortcut on the desktop. Nothing needs root.
#
#   sh CardMakerPro-...-Setup.run                 install, or replace an older version
#   sh CardMakerPro-...-Setup.run --no-desktop    without the desktop shortcut
#
# To remove it again:  ~/.local/opt/CardMakerPro/uninstall.sh
set -e
desktop=--desktop
for a in "$@"; do
    case "$a" in
        --no-desktop) desktop= ;;
        *) sed -n '2,8p' "$0" | sed 's/^# \{0,1\}//'; exit 1 ;;
    esac
done

to="$HOME/.local/opt/CardMakerPro"
echo "Installing Card Maker Pro in $to"
mkdir -p "$HOME/.local/opt"
new=$(mktemp -d "$HOME/.local/opt/.cardmaker-XXXXXX")
trap 'rm -rf "$new"' EXIT
line=$(awk '/^__PROGRAM_BELOW__$/ { print NR + 1; exit }' "$0")
tail -n +"$line" "$0" | tar -xzf - -C "$new"

# Files you saved in an older version's folder stay: the new files go over the old ones.
mkdir -p "$to"
rm -f "$to/CardMakerPro"
cp -R "$new/CardMakerPro/." "$to/"
(cd "$new/CardMakerPro" && find . -type f) > "$to/installed-files.txt"

cat > "$to/uninstall.sh" <<'UNINSTALL'
#!/bin/sh
# Removes Card Maker Pro: only the files Setup put here, and the folder if nothing else is in it.
# Your calibration and layouts stay in ~/.config/CardMakerPro.
cd "$(dirname "$0")" || exit 1
[ -f installed-files.txt ] && [ -f install-menu-entry.sh ] || { echo "Card Maker Pro is not in this folder." >&2; exit 1; }
./install-menu-entry.sh --remove
while IFS= read -r f; do rm -f "$f"; done < installed-files.txt
rm -f installed-files.txt uninstall.sh
find . -mindepth 1 -depth -type d -exec rmdir {} \; 2>/dev/null
here=$(pwd)
cd .. && if rmdir "$here" 2>/dev/null; then echo "Card Maker Pro has been removed."
else echo "Card Maker Pro has been removed. Files of yours are still in $here"; fi
UNINSTALL
chmod 755 "$to/uninstall.sh"
"$to/install-menu-entry.sh" $desktop
echo "Done. Start it from the application menu or the desktop."
exit 0
__PROGRAM_BELOW__
