#!/usr/bin/env python3
"""Make the Card Maker Pro six-card jig: STL, 3MF and STEP, from the numbers below.

    pip install cadquery shapely
    python jig/make_jig.py

An original design. It bolts to the Lumos Ultra's 33 mm hole grid. Coordinates are millimetres
from the hole at the middle of the bed as MakeIt shows it: u to the right, v down. The slot
positions built into the program (JigProfile.Standard) belong to the pocket corners below, so a
change to PU, PV, POCKET_W or POCKET_H means calibrating again.
"""
import math, os, re, zipfile
import cadquery as cq
from shapely.geometry import Polygon, box
from shapely.ops import unary_union

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
RES = os.path.join(ROOT, "src", "CardMakerPro.Core", "Resources")

SIDE = 207.0                      # fits a 210 mm bed
TOP, FLOOR = 5.5, 4.7             # card 0.18 mm on the floor = surface at 4.88
PU = (-88.98, 2.47)               # left edges of the two columns
PV = (-93.25, -27.25, 38.75)      # top edges of the three rows
POCKET_W, POCKET_H = 86.3, 54.7   # card 85.5 x 54: push it up and to the left
HOLE_D = 3.25
HOLES = [(u, v) for u in (-99, 99) for v in (-99, -66, -33, 0, 33, 66, 99)] + [(0, -33), (0, 33)]
WINDOW = 16.0                     # focus window: divider cut to floor level, |v| < WINDOW/2
RECESS, RAISE = 0.8, 0.6          # lettering sits in a recess and stops 0.2 mm short of the top


def prism(poly, z0, z1):
    """A shapely polygon (u, v) as a solid between two heights."""
    f = lambda ring: [cq.Vector(x, -y, z0) for x, y in ring.coords[:-1]]
    wire = lambda pts: cq.Wire.makePolygon(pts, close=True)
    return cq.Workplane(obj=cq.Solid.extrudeLinear(wire(f(poly.exterior)), [wire(f(h)) for h in poly.interiors], cq.Vector(0, 0, z1 - z0)))


def polys(g):
    return [p for p in (g.geoms if hasattr(g, "geoms") else [g]) if isinstance(p, Polygon) and p.area > 0.02]


def even_odd(rings):
    r = Polygon()
    for q in sorted((Polygon(x).buffer(0) for x in rings), key=lambda p: -p.area):
        r = r.symmetric_difference(q)
    return r


def winding(rings):
    """A glyph: its strokes may overlap, and run the same way round; holes run the other way."""
    area = lambda r: sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(r, r[1:] + r[:1]))
    big = max(rings, key=lambda r: abs(area(r)))
    same = [Polygon(r).buffer(0) for r in rings if area(r) * area(big) > 0]
    holes = [Polygon(r).buffer(0) for r in rings if area(r) * area(big) < 0]
    return unary_union(same).difference(unary_union(holes))


def logo():
    """The Isotope NW mark, wordmark and NW box from artwork/isotopenw-logo.svg: name -> outline, SVG units."""
    s = open(os.path.join(ROOT, "artwork", "isotopenw-logo.svg"), encoding="utf-8").read()
    out = {}
    for name in ("mark", "word", "box"):
        d = re.search(rf'<path id="{name}" d="([^"]+)"', s).group(1)
        rings = [[tuple(map(float, p.split(","))) for p in c.split()] for c in re.findall(r"M([^Z]+)Z", d.replace("L", " "))]
        out[name] = even_odd(rings)
    return out


def text(s, cap, bold=True):
    """Lettering as an outline with its baseline at v = 0, starting at u = 0."""
    from fontTools.ttLib import TTFont
    from fontTools.pens.recordingPen import DecomposingRecordingPen
    f = TTFont(os.path.join(RES, f"Montserrat-{'Bold' if bold else 'Regular'}.ttf"))
    gs, cm, x, parts = f.getGlyphSet(), f.getBestCmap(), 0, []
    z = cap / f["OS/2"].sCapHeight
    for ch in s:
        g = cm[ord(ch)]
        pen = DecomposingRecordingPen(gs); gs[g].draw(pen)
        rings, cur = [], []
        for op, a in pen.value:
            if op == "moveTo": cur = [a[0]]
            elif op == "lineTo": cur.append(a[0])
            elif op == "curveTo":
                p0 = cur[-1]
                for i in range(1, 7):
                    t = i / 6; w = 1 - t
                    cur.append(tuple(w**3 * p0[k] + 3 * w * w * t * a[0][k] + 3 * w * t * t * a[1][k] + t**3 * a[2][k] for k in (0, 1)))
            elif op == "qCurveTo":
                for i in range(len(a) - 1):
                    c = a[i]; e = a[i + 1] if i == len(a) - 2 else ((c[0] + a[i + 1][0]) / 2, (c[1] + a[i + 1][1]) / 2); p0 = cur[-1]
                    for j in range(1, 6):
                        t = j / 5; w = 1 - t
                        cur.append(tuple(w * w * p0[k] + 2 * w * t * c[k] + t * t * e[k] for k in (0, 1)))
            elif op == "closePath" and len(cur) > 2: rings.append(cur)
        if rings: parts.append(winding([[((q[0] + x) * z, -q[1] * z) for q in r] for r in rings]))
        x += f["hmtx"][g][0]
    return unary_union(parts)


def place(g, u=None, v=None, height=None):
    """Scale to a height and put the outline's left edge at u, its middle at v."""
    from shapely import affinity as A
    b = g.bounds
    if height: g = A.scale(g, height / (b[3] - b[1]), height / (b[3] - b[1]), origin=(b[0], b[1])); b = g.bounds
    return A.translate(g, (u - b[0]) if u is not None else 0, (v - (b[1] + b[3]) / 2) if v is not None else 0)


def row(parts, u0, u1, v):
    """Outlines side by side, centred between u0 and u1. parts: (outline, gap before)."""
    w = sum(p.bounds[2] - p.bounds[0] + gap for p, gap in parts)
    u = (u0 + u1 - w) / 2; r = []
    for p, gap in parts:
        u += gap; q = place(p, u, v); r.append(q); u = q.bounds[2]
    return r


def build(plain=False):
    body = cq.Workplane("XY").box(SIDE, SIDE, TOP, centered=(True, True, False)).edges("|Z").fillet(4).faces(">Z").edges().chamfer(0.5)
    cut = lambda b, p, z0: b.cut(prism(p, z0, TOP + 1))
    for v in PV:
        for c, u in enumerate(PU):
            body = cut(body, box(u, v, u + POCKET_W, v + POCKET_H), FLOOR)
            # A little room in the corner the card is pushed into, so a burr there cannot hold it off.
            body = body.cut(cq.Workplane("XY", origin=(u, -v, FLOOR)).circle(0.9).extrude(3))
            # A thumb notch on the outer end, 1 mm below the card, to lift it out.
            nu = u + 3 if c == 0 else u + POCKET_W - 3
            body = body.cut(cq.Workplane("XY", origin=(nu, -(v + POCKET_H / 2), FLOOR - 1)).circle(8.5).extrude(4))
    body = cut(body, box(PU[0] + POCKET_W - 1, -WINDOW / 2, PU[1] + 1, WINDOW / 2), FLOOR)
    for i, v in enumerate(() if plain else PV):
        for c, u in enumerate(PU):
            n = place(text(str(i * 2 + c + 1), 13), u + POCKET_W / 2 - 5, v + POCKET_H / 2)
            for p in polys(n): body = body.cut(prism(p, FLOOR - 0.4, FLOOR + 1))
    for u, v in HOLES:
        body = body.cut(cq.Workplane("XY", origin=(u, -v, -1)).circle(HOLE_D / 2).extrude(9))
        body = body.cut(cq.Workplane("XY", origin=(u, -v, TOP - 0.6)).circle(HOLE_D / 2).workplane(offset=0.61).circle(HOLE_D / 2 + 0.6).loft())

    if plain: return body, None

    # Lettering in the two bars between the rows, each half its own shallow recess.
    L = logo(); mark, word, nw = L["mark"], L["word"], L["box"]
    up = Polygon([(0, 4), (2.6, 0), (5.2, 4)]); left = Polygon([(0, 2.6), (4, 0), (4, 5.2)])
    h = 8.3
    bars = [(-86.5, -4.5, -33, [(place(mark, 0, 0, 7.9), 0), (place(word, 0, 0, 5.2), 2.0), (place(nw, 0, 0, 7.0), 1.8)]),
            (4.5, 86.5, -33, [(text("CARD MAKER PRO", 5.2), 0)]),
            (-86.5, -4.5, 33, [(up, 0), (text("THIS WAY UP ON SCREEN", 2.9), 2), (up, 2)]),
            (4.5, 86.5, 33, [(up, 0), (left, 1.5), (text("PUSH CARDS UP AND LEFT", 2.9), 2)])]
    raised = None
    for u0, u1, v, parts in bars:
        r = row(parts, u0, u1, v)
        b = unary_union(r).bounds
        assert b[2] - b[0] < u1 - u0 - 3, "lettering too wide"
        body = cut(body, box(b[0] - 1.6, v - h / 2, b[2] + 1.6, v + h / 2).buffer(0), TOP - RECESS)
        for g in r:
            # Drop slivers a 0.4 mm nozzle cannot lay down, keep the rest exactly.
            for p in polys(g.buffer(-0.12).buffer(0.12).simplify(0.01)):
                s = prism(p, TOP - RECESS, TOP - RECESS + RAISE)
                raised = s if raised is None else raised.add(s)
    return body, cq.Compound.makeCompound(raised.vals())


def mesh(shape):
    v, t = shape.tessellate(0.02, 0.2)
    return [(p.x, p.y, p.z) for p in v], t


def write_3mf(path, parts):
    """Two parts in one object, so a slicer can give the lettering its own colour."""
    obj = ""
    for i, (name, (v, t)) in enumerate(parts, 1):
        obj += (f'<object id="{i}" type="model" name="{name}"><mesh><vertices>' + "".join(f'<vertex x="{x + SIDE / 2:.4f}" y="{y + SIDE / 2:.4f}" z="{z:.4f}"/>' for x, y, z in v)
                + "</vertices><triangles>" + "".join(f'<triangle v1="{a}" v2="{b}" v3="{c}"/>' for a, b, c in t) + "</triangles></mesh></object>")
    n = len(parts) + 1
    model = ('<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" xml:lang="en-US" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02">'
             '<metadata name="Title">Card Maker Pro six-card jig</metadata><metadata name="Designer">Isotope NW</metadata><metadata name="LicenseTerms">MIT</metadata><resources>'
             + obj + f'<object id="{n}" type="model" name="Card Maker Pro six-card jig"><components>' + "".join(f'<component objectid="{i}"/>' for i in range(1, n))
             + f'</components></object></resources><build><item objectid="{n}"/></build></model>')
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", '<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/></Types>')
        z.writestr("_rels/.rels", '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/></Relationships>')
        z.writestr("3D/3dmodel.model", model)


if __name__ == "__main__":
    body, letters = build()
    whole = body.val().fuse(*letters.Solids())
    name = os.path.join(HERE, "Card Maker Pro - 6 Card Jig")
    cq.exporters.export(build(plain=True)[0], name + " (no lettering).step")   # for changing in CAD
    whole.exportStl(name + ".stl", 0.02, 0.2)
    write_3mf(name + ".3mf", [("Jig", mesh(body.val())), ("Lettering", mesh(letters))])
    b = whole.BoundingBox()
    print(f"size {b.xlen:.2f} x {b.ylen:.2f} x {b.zlen:.2f} mm, volume {whole.Volume() / 1000:.0f} cm3, valid {whole.isValid()}, solids {len(whole.Solids())}")
