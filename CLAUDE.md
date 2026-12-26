# Working on Card Maker Pro

Context for anyone, human or model, picking this up cold. `README.md` is for users, `TODO.md` is
what to do next.

## Layout

```
src/CardMakerPro.Core/       engine, no UI: Imaging, Lettering, MakeIt, jig positions, trays, QR
src/CardMakerPro/            Avalonia desktop app. Windows are written in C#, no XAML
tests/CardMakerPro.Tests/    a plain console program with its own few lines of test runner
jig/                         make_jig.py and the files it makes
Examples/                    one folder per example: picture, prompt, .cardtray. .wws files are not in git
artwork/                     logo (vector), icon, splash and the scenes they were rendered from
packaging/, publish.*        release zips and installers (Inno Setup, .dmg, .run); docs/build_guide.py prints the PDF guide
```

## Build, run, test

```powershell
dotnet build CardMakerPro.slnx -warnaserror
dotnet run --project tests\CardMakerPro.Tests
dotnet run --project src\CardMakerPro -- --demo
```

`--screenshot x.png --window main|editor|lettering|qr|prompt|calibrate1..5|written|splash|safety`
captures a window. `--write tray.cardtray out.wws` writes a file without a window.

## Conventions that are load-bearing

- **MakeIt files are plain JSON.** Never read, write or describe MakeIt's own newer format here.
- **One picture pixel is one laser dot**: 84 x 52.5 mm at 1016 DPI = 3360 x 2100. Do not resample.
- **The tone curve belongs to its settings** (20 %, 50 kHz, 100 µs, 1016 DPI, Jarvis, black anodized
  aluminum). Change either and the other must be measured again.
- **Pixels are inverted for MakeIt** (dark = burn); everywhere else 1 = bright mark.
- **Positions are canvas millimetres of the card's centre**, x right, y down, angle clockwise. Slots are
  numbered as MakeIt's screen shows them.
- **Lettering outlines never overlap** and fill the same with either fill rule (there is a test).
- **`JigProfile.Standard` and `jig/make_jig.py` go together.** Moving a pocket means a new calibration.
- The MakerWorld jig is not ours: its positions may be built in, its model may not be shipped.
- **The updater's names are a contract** with packaging/make_bundle.py and the release workflow.
- **Every control has a tooltip**, and every non-code file is listed in `CardMakerPro.slnx`
  (`tools/check_solution.py`).
- **A .cardtray is a PNG** with the tray in a private chunk (`TrayFile`), so Explorer can show it.
- **"Reversed in MakeIt" is normal.** Never let wording suggest changing the picture to fix it.
- American spelling in anything users read.
- **Test locally before GitHub.** Nothing is pushed until Lee says so.
