Card Maker Pro
==============

An Isotope NW production. Free, open source (MIT), from
https://github.com/LeeGillie/CardMakerPro

Card Maker Pro turns pictures into photo-quality engraved metal cards, six at
a time, for the WeCreat Lumos Ultra's UV laser. Load a picture, add lettering
or a QR code, fill the slots of the printable six-card jig, and write a MakeIt
project that is ready to engrave.

It runs entirely on your own computer. The only thing it ever sends is a
once-a-day question to GitHub asking whether a newer version exists.

READ THE USER GUIDE FIRST: Card-Maker-Pro-User-Guide.pdf in this folder, or
"User guide" at the top of the program's window.


SAFETY - READ SAFETY.txt FIRST
------------------------------

The Lumos Ultra is a Class 4 laser. Safety is your responsibility: read
SAFETY.txt in this folder before you start. Check every job in MakeIt before
pressing Start, stay with the machine while it runs, wear eyewear rated for
355 nm, use extraction, and keep a fire extinguisher at hand. Unofficial
software, not made, endorsed or supported by WeCreat. Provided as is, without
warranty; use at your own risk.


BUG REPORTS AND IDEAS
---------------------

https://github.com/LeeGillie/CardMakerPro/issues (or "Report a problem" at
the top of the program's window).


WHAT'S IN THIS FOLDER
---------------------

  Windows   CardMakerPro.exe                  the program
  Mac       CardMakerPro.app                  the program
  Linux     CardMakerPro                      the program
            card-maker-pro.png                its icon
            install-menu-entry.sh             adds it to your application menu
  All       Card-Maker-Pro-User-Guide.pdf     the user guide
            Examples                          finished cards to open or change
            README.txt                        this file
            SAFETY.txt                        safety, risks and disclaimer
            LICENSE.txt                       the MIT license
            THIRD-PARTY-NOTICES.txt           open-source parts and licenses

Nothing else is needed. The .NET runtime is built into the program, so there
is nothing to install first.

Keep the files together in this CardMakerPro folder, somewhere you can
write to: Documents, your home folder, or a tools folder all work. Avoid
C:\Program Files on Windows: the program cannot update itself there.

THIS IS ALSO THE FOLDER THE INSTALLERS MAKE. If you used Setup or the Mac disk
image, there is nothing to unzip and the menu entry is already there: skip to
THE LASER below.

IF YOU DOWNLOADED THE ZIP, UNZIP IT FIRST. On Windows, right-click the zip, choose "Extract All...", and
pick where the folder should go. Double-clicking a zip only shows what is
inside it, and the program cannot run from there.


STARTING IT
-----------

Windows   Double-click CardMakerPro.exe. The first time, Windows may show
          a blue "Windows protected your PC" box, because the program is free
          and not code-signed. Click "More info", then "Run anyway".
          For a desktop shortcut: right-click CardMakerPro.exe, choose
          Show more options > Send to > Desktop (create shortcut).

Mac       Drag CardMakerPro.app into Applications if you like (or leave
          it in this folder), then double-click it. The first time, macOS
          will refuse because it is from an unidentified developer. Open
          System Settings > Privacy & Security, scroll down, click
          "Open Anyway" next to the message about CardMakerPro, and
          confirm. If macOS instead says the app "is damaged", open Terminal
          and run
              xattr -dr com.apple.quarantine /path/to/CardMakerPro.app
          then double-click it again. It is not damaged; that is how macOS
          words the quarantine on unsigned downloads.

Linux     Double-click CardMakerPro in your file manager, or in a
          terminal in this folder run   ./CardMakerPro
          To add it to your application menu, run   ./install-menu-entry.sh
          (./install-menu-entry.sh --remove takes it out again).
          Needs a desktop with X11 or XWayland, and the fontconfig, libX11,
          libICE and libSM libraries, which almost every desktop already has.


THE LASER
---------

The program does not talk to the laser. It writes MakeIt project files, which
you open, check and start in WeCreat's MakeIt software. The jig files are
inside the program: "Get the jig files" saves them to a folder.


UPDATES
-------

When the program starts it asks GitHub, at most once a day, whether a newer
version has been released. If there is one, a green bar at the top says so:

  - "Update now" downloads the new version, checks it against the checksum
    GitHub publishes for it, starts it once to be sure it runs, then
    replaces the program in this folder and restarts. If any check fails,
    nothing is changed. Your calibration is kept in your user profile, not in
    this folder, so an update never touches it.
  - "What's new" opens the release notes.
  - "Skip this version" hides the bar until the next version comes out.

"Check for updates" at the top of the window asks straight away. "What's new"
there shows the release notes for this version and earlier ones at any time.

To update by hand instead, download the zip for your computer from
https://github.com/LeeGillie/CardMakerPro/releases/latest
and unzip it over this folder, replacing the files.

Which zip is yours:

  Windows 10/11, ordinary PC                  CardMakerPro-...-win-x64.zip
  Windows on ARM (Surface Pro X, Snapdragon)  CardMakerPro-...-win-arm64.zip
  Windows, 32-bit                             CardMakerPro-...-win-x86.zip
  Mac with Apple silicon (M1 and later)       CardMakerPro-...-osx-arm64.zip
  Mac with an Intel processor                 CardMakerPro-...-osx-x64.zip
  Linux, ordinary PC                          CardMakerPro-...-linux-x64.zip
  Linux on ARM (Raspberry Pi 4/5)             CardMakerPro-...-linux-arm64.zip


CHECKING A DOWNLOAD
-------------------

The program is not code-signed, so the checksums are how you confirm a download is
the file the release actually built. SHA256SUMS.txt is attached to every
release:

  macOS / Linux   sha256sum -c SHA256SUMS.txt --ignore-missing
  Windows         certutil -hashfile CardMakerPro-...-win-x64.zip SHA256
                  (compare with the line for that file by eye)

The in-place update does this check for you.


WHERE YOUR WORK IS KEPT
-----------------------

Trays and MakeIt files go where you save them. The program keeps its
preferences, your jig calibration and your saved layouts here:

  Windows       %APPDATA%\CardMakerPro
  Mac, Linux    ~/.config/CardMakerPro


REMOVING IT
-----------

Installed with Setup? Windows: Settings > Apps. Linux: run ./uninstall.sh in
this folder. Mac: drag the Card Maker Pro folder to the Trash.

Used the zip? On Windows, first run   CardMakerPro.exe --unregister   in this folder, so
Windows stops opening .cardtray files with it. Then delete this folder (on a
Mac, CardMakerPro.app). Your calibration stays in
the folder above until you delete that too. On Linux, run
./install-menu-entry.sh --remove first if you added the menu entry.


LICENSE
-------

MIT - see LICENSE.txt. Free to use, copy and share, with no warranty. See
THIRD-PARTY-NOTICES.txt for the open-source components inside.
