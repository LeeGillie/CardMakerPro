---

## Which file do I want?

| You are on | Download |
|---|---|
| **Windows 10/11, ordinary PC** | `CardMakerPro-*-win-x64-Setup.exe` |
| Windows on ARM (Surface Pro X, Snapdragon) | `CardMakerPro-*-win-arm64-Setup.exe` |
| Windows, 32-bit | `CardMakerPro-*-win-x86-Setup.exe` |
| **Mac with Apple silicon (M1 and later)** | `CardMakerPro-*-osx-arm64.dmg` |
| Mac with an Intel processor | `CardMakerPro-*-osx-x64.dmg` |
| **Linux, ordinary PC** | `CardMakerPro-*-linux-x64-Setup.run` |
| Linux on ARM (Raspberry Pi 4/5) | `CardMakerPro-*-linux-arm64-Setup.run` |
| Every example, with its MakeIt file (made for our jig) | `CardMakerPro-Examples.zip` |
| Just the printable jig (STL, 3MF, STEP) | `CardMakerPro-Jig.zip` |

- **Windows:** run Setup. It adds Card Maker Pro to the Start menu and, if you leave the box ticked, puts a
  shortcut on the desktop. No administrator rights needed. Remove it from *Settings → Apps*.
- **Mac:** open the disk image and drag the **Card Maker Pro** folder onto **Applications**. It is then in
  Launchpad; drag it to the Dock to keep it handy. To remove it, drag the folder to the Trash.
- **Linux:** run `sh CardMakerPro-*-Setup.run`. It adds a menu entry and a desktop shortcut, for your user
  only, without root. Remove it with `~/.local/opt/CardMakerPro/uninstall.sh`.

The .NET runtime is inside, so there is nothing else to install. Removing the program leaves your calibration
and saved layouts in your user profile.

**Prefer no installer?** The `.zip` for each platform holds the same program in one folder you can put
anywhere you can write to. The program also uses these files to update itself. Unzip first; do not run it
from inside the zip. The **user guide** is in every download, and on its own as `Card-Maker-Pro-User-Guide.pdf`.

Supported platforms, and what has been confirmed on each:
[README](https://github.com/LeeGillie/CardMakerPro#supported-platforms).

## Updating

The program asks GitHub once a day whether a newer release exists and shows a green bar when there
is one. **Update now** downloads the zip for your computer, checks it against the checksum
GitHub publishes, starts the new copy once to be sure it runs, then replaces the program and
restarts. If any check fails, nothing is changed. If the check itself fails (no internet),
nothing happens at all.

## These builds are not code-signed

Card Maker Pro is a free tool and there is no certificate behind it, so your operating system will
treat it as software from an unidentified developer.

**Edge or Chrome** may say the installer *"isn't commonly downloaded"*. In the list of downloads, open the
**…** menu and choose **Keep**, then **Keep anyway**.

**Windows** shows a blue *"Windows protected your PC"* SmartScreen dialog when you run Setup. Click
**More info**, then **Run anyway**.

**macOS** refuses the first time. Open *System Settings → Privacy & Security*, scroll down
and click **Open Anyway** next to the message about CardMakerPro. If it instead claims the
app is damaged, that is how macOS words the quarantine on unsigned downloads:

```
xattr -dr com.apple.quarantine "/Applications/Card Maker Pro/CardMakerPro.app"
```

**Linux** does not object.

## Checking what you downloaded

`SHA256SUMS.txt` is attached. (The in-place updater does this check for you.)

```
sha256sum -c SHA256SUMS.txt --ignore-missing                # macOS and Linux
certutil -hashfile CardMakerPro-*-win-x64-Setup.exe SHA256    # Windows, compare by eye
```

## Safety

The Lumos Ultra is a Class 4 laser. Card Maker Pro only writes project
files; you check them in MakeIt and press Start yourself. Unofficial software, not made, endorsed or supported
by WeCreat. Use at your own risk.
