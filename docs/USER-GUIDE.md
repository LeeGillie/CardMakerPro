# Card Maker Pro User Guide

Card Maker Pro turns pictures into photo-quality engraved cards on black anodized aluminum, six at a
time, for the UV laser of a WeCreat Lumos Ultra. You choose the pictures and wording; it does the
tone correction, places everything on the jig, and writes a MakeIt project that is ready to engrave.

## Before you start

You need:

- A WeCreat Lumos Ultra with its **UV laser** and WeCreat's MakeIt software.
- **Black anodized aluminum cards**, credit-card size (about 85.5 × 54 mm). The built-in settings were
  made with these: [Marspark 300 Pcs Metal Business Cards, Black (Amazon)](https://www.amazon.com/dp/B0BBMPXHSX).
  Choose the **Black** option.
- The **six-card jig**. Click **Get the jig files** in the program and print it (see *The jig* below).

The listing gives the cards' thickness as 0.21 mm. Ours measured 0.18 mm, which is what the program
starts with, so measure one of yours with calipers. Other black cards may fit the jig but can burn lighter
or darker: try one card before making a set.

Read the safety notice. The Lumos Ultra is a Class 4 laser, and safety is your responsibility.

## Installing

Get the installer for your computer from the
[latest release](https://github.com/LeeGillie/CardMakerPro/releases/latest). It needs no administrator rights.

- **Windows:** run the `Setup.exe`. Card Maker Pro goes in the Start menu, with a desktop shortcut unless you
  untick it. If the browser says the file "isn't commonly downloaded", choose **Keep** in its **…** menu. If a blue "Windows protected your PC" box appears, click **More info**, then **Run anyway**: the
  program is free and not code-signed.
- **Mac:** open the `.dmg` and drag the **Card Maker Pro** folder onto **Applications**. The first time, open
  *System Settings > Privacy & Security* and click **Open Anyway**.
- **Linux:** run `sh` followed by the name of the `Setup.run` file. It adds a menu entry and a desktop shortcut.

To remove it: *Settings > Apps* on Windows, the Trash on a Mac, `~/.local/opt/CardMakerPro/uninstall.sh` on
Linux. Your calibration and layouts are kept.

## Your first cards

1. **Get a picture.** Click **Art prompt for ChatGPT**, say what the picture should show, press
   **Copy**, and paste it into ChatGPT. Save the picture it makes at full size.
2. **Add it.** Click **Add a picture** and choose the file. It opens in the card editor.
3. **Add wording, if you want any.** On the **Lettering** tab, choose a layout, press **Use**, and type
   over the sample words.
4. **Choose how many.** Set **Slots to fill** and press **Add to tray**.
5. **Fill the other slots** with more cards, or leave them empty.
6. **Write the file.** Click **Write MakeIt file**, then follow the short list it shows you.

## Examples

Click **Examples…** for finished trays, with their pictures and, where there is one, the prompt that made
the picture. Open one, change what you like, and keep your version with **Save tray as**. An update can
replace the examples that came with the program, so save your own work somewhere else.

To burn an example, write a MakeIt file from it yourself. The ready-made ones in the separate Examples
download use the positions built in for our jig, not the ones you calibrated.

## The tray

The six slots are laid out as MakeIt's screen shows the bed: 1 is the top left, 6 the bottom right.

- **Click** a slot to select it. **Double-click** to edit its card, or to add a picture to an empty slot.
- **Drop** a picture file on a slot to add it there.
- **Add copies** puts one or more cards exactly like the selected one in free slots.
- **Remove** (or the Delete key) frees a slot.
- When you edit a card that has copies in the tray, **Change all cards like this** updates them
  together. Untick it to change only that one.

**Save tray** keeps the pictures, wording and settings in one `.cardtray` file, so you can come back and
change them. On Windows, double-click a tray file to open it, and Explorer shows a picture of its cards
(use Medium icons or larger). Card Maker Pro cannot open MakeIt files again, so save the tray as well as writing the
MakeIt file.

## The card editor

The big picture shows what to expect on the finished card. The dashed line is a 5% margin: keep faces
and other important detail inside it.

### Picture

| Setting | What it does |
|---|---|
| Zoom | Crops closer in. You can also use the mouse wheel. Drag the picture to choose which part to keep. |
| Auto levels | Makes the darkest parts black and the brightest white. Best left on. |
| Brightness, Contrast | Lighter or darker middle tones; more or less difference between light and dark. |
| Clarity | Brings out texture such as feathers, rock and cloth. |
| Sharpness | Crisper edges. |
| Clean blacks | Leaves everything darker than this as untouched black card. |
| My picture is black on white | Swaps light and dark. Only for line art, logos or scans on a white background. Leave it off for photos. |
| Tone curve | The measured correction for UV on black anodized aluminum. Leave it on. |

Use **Show** to compare the finished card with the original, with what would come out without the tone
curve, and with how MakeIt will show it. Double-click a slider's name to go back to its usual setting.

### Lettering

A card can have any number of lines, or none. Each has its own font, size, position and alignment.

- **Layouts** are ready-made arrangements. Wording you already typed is kept where the fields match.
  **Save layout** adds your own to the list.
- **＋ Text** and **＋ Rule** add a line of lettering or a thin line. Leave a field empty and it stays off
  the card.
- **Drag** a line on the picture to move it, or use the arrow keys for 0.1 mm steps (1 mm with Shift).
- **Widest** makes long lines smaller so they fit.
- **Clear area** fades the picture to black behind the lettering so it reads well.

Montserrat and Cabin are built in. Any other font on your computer works too, and the laser's computer
does not need it: lettering is written as shapes.

### QR code

Tick **Put a QR code on this card** and type what it should hold. A short web address makes the easiest
code to scan. The program warns you when the squares get too small for phones. **Scan the first finished
card before making more.**

## Engraving

After writing the file:

1. Open it in MakeIt with the Lumos Ultra and its UV laser selected.
2. **The pictures look like negatives in MakeIt, and that is right.** MakeIt burns the dark parts, so the
   cards come out like the preview in Card Maker Pro. Do not reverse the picture to make MakeIt look right.
3. Check that **Thickness** shows the number Card Maker Pro gave you (4.88 for 0.18 mm cards in this
   jig). If it shows 0 or something else, type the number and press **Refresh**. A wrong thickness means
   a blurred or missing picture.
4. Load the cards, clean and flat, **pushed up and to the left** as the screen shows it.
5. Do not move anything on MakeIt's canvas.
6. Close the door, turn on extraction, and press Start. Stay with the machine.

**Save the MakeIt material** writes a small file you import into MakeIt once (Material preview, then
Import). After that, picking *Black Anodized Cards 0.18mm in 6-Card Jig* sets the thickness for you.

### The settings it uses

| | Picture | Lettering |
|---|---|---|
| Mode | Bitmap, Jarvis | Fill |
| Power | 20% | 20% |
| Frequency | 50 kHz | 50 kHz |
| Resolution | 1016 DPI | 400 lines per cm |
| Time per dot / speed | 100 µs | 250 mm/s |
| Passes | 1 | 1 |

They were chosen by engraving test patches on real cards. This is the first test card:

![Gray test patches engraved with different settings](images/gray-test.jpg)

Rows A to D try four resolutions with four dot times, E tries power, F frequency, and G the way grays are
broken into dots. Most patches wash out: their middle grays turn nearly white. A good one keeps its steps
apart and its ball round. The final settings and the tone curve were measured on later cards.

The tone curve belongs to these settings. Change the power, dots or resolution in MakeIt and the grays
will come out wrong.

## The jig

The jig prints flat, without supports, on a bed of at least 210 × 210 mm. PETG is a good choice. The
3MF file keeps the raised lettering as a separate part, so it can be a second color. Do not scale the
model: its height is what puts the cards in focus. The README saved with the jig files has the printing
notes.

Card Maker Pro also has positions for the business card jig from MakerWorld that the calibration was
first done on. Choose the jig you have under **Jig**. Each keeps its own calibration.

## Calibrating

The built-in slot positions were measured on one machine. Yours will differ a little, so run
**Calibrate** once with your jig and six spare cards. You will need calipers, a loupe with a scale or a
USB microscope.

1. **Mount the jig** and push a spare card into each slot, up and to the left.
2. **Set the focus height.** Enter your card's thickness; the program adds the jig's. The focus window
   between slots 3 and 4 lets you check it by eye with a scrap of card.
3. **Burn the test cards.** The program writes a file that puts a 76 × 44 mm rectangle and the slot
   number on each card.
4. **Measure the gaps** between the card's edges and the rectangle, and type them in. The program works
   out how far each slot has to move, and warns you if the numbers do not add up to a card.
5. **Save**, then burn the test again on the backs. When opposite gaps agree within about 0.2 mm, you
   are done.

You can measure only some of the slots. **Back to the built-in positions** undoes a calibration.

## When something is not right

| What you see | What to do |
|---|---|
| The picture is faint, blurred or missing | Check Thickness in MakeIt, press Refresh, and check the UV laser is selected. |
| The border is uneven on one card | Check the card is pushed up and to the left. If it is uneven every time, calibrate that slot. |
| The border is uneven on every card | The jig may have moved. Tighten it and calibrate. |
| The picture is washed out | Check the tone curve is on, and that nobody changed the power or dots in MakeIt. |
| Grays look blotchy | Use a larger picture, and clean the cards with alcohol first. |
| A phone will not scan the code | Make the code larger or its text shorter. Some phones need the card tilted away from glare. |
| The picture is reversed on the card | Untick *My picture is black on white* and write the file again. |
| MakeIt will not open the file | Say so with **Report a problem**, and include MakeIt's version number. |

## Updates and your files

The program asks GitHub once a day whether there is a newer version. **Update now** downloads it, checks
it, and restarts. Your calibration and saved layouts are kept in your user profile and are not touched:
`%APPDATA%\CardMakerPro` on Windows, `~/.config/CardMakerPro` on Mac and Linux.

Nothing else leaves your computer.
