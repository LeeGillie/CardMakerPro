![Six finished cards in the jig on the laser's bed](docs/images/cards-in-jig.jpg)

# Card Maker Pro

*An Isotope NW production.*

Photo-quality engraved cards on black anodized aluminum, six at a time, for the UV laser of a
**WeCreat Lumos Ultra**. Load your pictures, add lettering and a QR code if you want them, fill the
six slots, and write a MakeIt project that is ready to run.

The cards above are real ones, the same six as in the [Samples](Examples/Samples) tray. Close-up
photographs of each are in that folder.

![The six-card tray](docs/images/main.png)

**[Download the latest release](https://github.com/LeeGillie/CardMakerPro/releases/latest)** ·
[All releases](https://github.com/LeeGillie/CardMakerPro/releases)

> An early version. Cards have been engraved from its files, using the MakerWorld jig. **Our own jig has not
> been printed and tried yet**, so calibrate it on spare cards before a real set. See [TODO.md](TODO.md).

## What it does

- **Six-card tray.** Fill as many slots as you like with a card, add copies later, delete one to free
  its slot, and write the MakeIt file at any time.
- **Pictures that engrave well.** Crops to the card's 8:5 shape, tunes the picture, and applies a tone
  curve measured on real cards, so photographs do not come out washed out.
- **Flexible lettering.** As many or as few lines as a card needs, any font, ready-made layouts, and
  your own saved ones. Lettering is written as shapes, so the laser's computer needs no fonts.
- **Optional QR code** on any card, with a warning when it gets too small to scan.
- **A printable jig**, included as STL, 3MF and STEP, with its positions built in.
- **Guided calibration** to measure the six slots on your own machine.
- **Finished examples** to open, burn or change.
- **An art prompt** to copy and paste into ChatGPT.

![The card editor](docs/images/editor.png)

## Get started

1. Download the installer for your computer from the
   [latest release](https://github.com/LeeGillie/CardMakerPro/releases/latest) and run it. It adds Card Maker
   Pro to your menu, with a desktop shortcut on Windows and Linux. There are plain zips too.
2. Read the [User Guide](docs/USER-GUIDE.md).
3. Get card blanks. The settings were made with
   [Marspark 300 Pcs Metal Business Cards, Black (Amazon)](https://www.amazon.com/dp/B0BBMPXHSX). Other black
   anodized cards may need a test burn first.
4. Print the [jig](jig/README.md) and calibrate it once.

![The jig](docs/images/jig.jpg)

## Supported platforms

Windows 10/11 (x64, x86, ARM64), macOS 12 and later (Apple silicon and Intel), and Linux (x64 and
ARM64, with X11 or XWayland). Developed and used on Windows; the others are built and tested
automatically. The program updates itself in place on all of them.

## Safety

**Read [SAFETY.md](SAFETY.md) first.** The Lumos Ultra is a Class 4 laser and safety is your
responsibility. Card Maker Pro never talks to the laser: it writes project files that you check and
start in MakeIt. Unofficial software, not made, endorsed or supported by WeCreat.

## Build it yourself

Needs the .NET 10 SDK.

```
dotnet build CardMakerPro.slnx
dotnet run --project tests/CardMakerPro.Tests
dotnet run --project src/CardMakerPro -- --demo
```

## License

MIT, see [LICENSE](LICENSE). The Isotope NW name and logo belong to Isotope NW and are not covered by
that license. Open-source parts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
