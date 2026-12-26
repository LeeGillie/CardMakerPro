# The six-card jig

> **Not proven yet.** This jig has been checked as a model but not printed and used. Its built-in positions
> come from cards measured in another jig. Calibrate it on spare cards first, and tell us how it fits.

Holds six credit-card-size cards (85.5 × 54 mm, about 0.18 mm thick) on the WeCreat Lumos Ultra
bed, so one MakeIt file engraves all six. Designed by Isotope NW for Card Maker Pro. MIT
license: print it, change it, share it.

It was measured with these cards:
[Marspark 300 Pcs Metal Business Cards, Black (Amazon)](https://www.amazon.com/dp/B0BBMPXHSX). The listing says
0.21 mm thick; ours measured 0.18 mm.

| File | Use it for |
|---|---|
| `Card Maker Pro - 6 Card Jig.3mf` | Most slicers (Bambu Studio, OrcaSlicer, PrusaSlicer, Cura). The raised lettering is a separate part, so it can have its own color. |
| `Card Maker Pro - 6 Card Jig.stl` | Any slicer. One solid piece, in millimeters. |
| `Card Maker Pro - 6 Card Jig (no lettering).step` | Changing the design in CAD. |

`make_jig.py` (in the project on GitHub) makes all three from a short list of dimensions.

## Printing

- **Size:** 207 × 207 × 5.5 mm. It needs a bed of at least 210 × 210 mm. Print it as it lies: flat
  side down, no supports.
- **Material:** PETG. PLA also works but softens sooner if the machine gets warm.
- **Layers:** 0.2 mm. The pocket floors are 4.7 mm high and the top is 5.5 mm, and the card's
  height is what sets the focus, so do not scale the model.
- **Walls 3, top layers 5, infill 25 %** or more, so the pocket floors come out flat.
- **Dry filament.** PETG that has taken up water strings, and strings under a card lift it.
- Let it cool on the plate before taking it off, so it stays flat. A brim helps if corners lift.
- Clean strings and blobs out of the pockets, above all along their top and left edges.

About 265 g of plastic if printed solid; roughly half that at 25 % infill.

## Fitting it

1. The holes match the bed's 33 mm hole grid. Use the screws that suit your bed, and tighten them
   evenly.
2. Turn the jig so **THIS WAY UP ON SCREEN** reads upright in MakeIt's camera view, with slot 1 at
   the top left.
3. **Push every card up and to the left** as the screen shows it. The thumb notches at the outer
   ends lift cards out again.
4. The gap in the divider between slots 3 and 4 is the **focus window**. Its floor is level with
   the pockets, so a scrap of card laid there is at focus height, where the machine's focus dots
   land.

Then run **Calibrate** in Card Maker Pro. Every machine and every print differs by a few tenths of
a millimeter, and that is enough to see on a card's border.
