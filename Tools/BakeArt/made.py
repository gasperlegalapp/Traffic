"""
Buildings made in code, for the kinds Kenney's City Kits do not have: row houses, apartment
blocks and high-rise homes, gas stations, restaurants, a strip of shops, office parks, workshops,
warehouses and big factories.

They are drawn to sit beside the kits' buildings: the same pale walls on a dark base, slate trim
and flat roofs with a raised edge, blue glass, and the kits' own green, terracotta and amber for
color. Each is built here in meters, on its lot with its front toward +x, out of boxes, roofs,
drums and flat panels, and bake.py writes it into the art file like any other model.

A kit building is one unit across and the game sizes it to part of its lot (ZoneView's Fill
table, copied in FILL below). These are divided by the same number, so a building that is wider
than one unit is simply one that takes up more of its lot: a gas station needs its forecourt.
"""
import math

import numpy as np

SQUARE = 50 / 3.28084
# How much of its lot a one-unit building is given, by zone and squares across. Keep in step with EditableMap.LotFill.
FILL = {"res": (0.6, 0.62, 0.5), "com": (0.78, 0.8, 0.52), "ind": (0.78, 0.8, 0.8)}

# Colors measured from the kits.
WALL = (234, 234, 240)
WALL_LOW = (216, 216, 228)
SLATE = (90, 96, 120)
SLATE_MID = (114, 120, 144)
SLATE_PALE = (150, 150, 174)
DARK = (60, 60, 72)
ROOF = (72, 72, 84)
GREEN = (78, 186, 132)
GREEN_DARK = (48, 156, 114)
GLASS = (126, 168, 228)
GLASS_PALE = (168, 198, 240)
BRICK = (216, 126, 90)
AMBER = (252, 192, 84)
ORANGE = (252, 156, 54)
# Colors of our own, kept as soft as the kits'.
RED = (222, 90, 84)
CREAM = (240, 222, 198)
SAGE = (174, 204, 186)
SKY = (168, 198, 228)
CONCRETE = (192, 192, 204)
ASPHALT = (96, 96, 108)
LINE = (240, 240, 246)
WOOD = (162, 120, 90)
WATER = (96, 192, 222)
LAWN = (114, 162, 84)
CAR_COLORS = [RED, (78, 168, 222), AMBER, WALL, SLATE_MID, GREEN_DARK]

UP = np.array([0.0, 1.0, 0.0])


def unit(v):
    v = np.array(v, float)
    n = np.linalg.norm(v)
    return v / n if n > 0 else UP.copy()


class Solid:
    """A building being put together: flat faces, each with the way it looks out and a color."""

    def __init__(self):
        self.faces = []   # (corners, a normal per corner, color)

    def poly(self, pts, normal, color):
        n = unit(normal)
        self.faces.append(([np.array(p, float) for p in pts], [n] * len(pts), color))

    def smooth(self, pts, normals, color):
        self.faces.append(([np.array(p, float) for p in pts], [unit(n) for n in normals], color))

    def box(self, x0, x1, y0, y1, z0, z1, color, top=None, bottom=False):
        self.poly([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], (1, 0, 0), color)
        self.poly([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], (-1, 0, 0), color)
        self.poly([(x0, y0, z1), (x0, y1, z1), (x1, y1, z1), (x1, y0, z1)], (0, 0, 1), color)
        self.poly([(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)], (0, 0, -1), color)
        self.poly([(x0, y1, z0), (x0, y1, z1), (x1, y1, z1), (x1, y1, z0)], (0, 1, 0), top or color)
        if bottom:
            self.poly([(x0, y0, z0), (x0, y0, z1), (x1, y0, z1), (x1, y0, z0)], (0, -1, 0), color)

    def flat(self, x0, x1, z0, z1, color, y=0.05):
        """A patch lying on the ground, or on a roof."""
        self.poly([(x0, y, z0), (x0, y, z1), (x1, y, z1), (x1, y, z0)], (0, 1, 0), color)

    def prism(self, profile, a0, a1, axis, color, caps="same", colors=None):
        """
        A shape with the same cross-section all the way along: profile is that section, corners in
        order as (across, up), and it runs from a0 to a1 along the x or the z axis. colors gives a
        color for each edge of the section in turn (None leaves that side open).
        """
        def at(t, y, a):
            return (a, y, t) if axis == "x" else (t, y, a)
        ct = sum(p[0] for p in profile) / len(profile)
        cy = sum(p[1] for p in profile) / len(profile)
        for i in range(len(profile)):
            p, q = profile[i], profile[(i + 1) % len(profile)]
            col = colors[i] if colors else color
            if col is None:
                continue
            n = (q[1] - p[1], -(q[0] - p[0]))
            if n[0] * ((p[0] + q[0]) / 2 - ct) + n[1] * ((p[1] + q[1]) / 2 - cy) < 0:
                n = (-n[0], -n[1])
            self.poly([at(p[0], p[1], a0), at(q[0], q[1], a0), at(q[0], q[1], a1), at(p[0], p[1], a1)], at(n[0], n[1], 0), col)
        if caps is not None:
            col = color if caps == "same" else caps
            self.poly([at(t, y, a0) for t, y in profile], at(0, 0, -1), col)
            self.poly([at(t, y, a1) for t, y in profile], at(0, 0, 1), col)

    def cyl(self, cx, cz, r, y0, y1, color, n=10, top=None, r1=None):
        """A drum standing up, or a cone if r1 is 0."""
        r1 = r if r1 is None else r1
        lean = (r - r1) / (y1 - y0)
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            ca, sa, cb, sb = math.cos(a), math.sin(a), math.cos(b), math.sin(b)
            pts = [(cx + r * ca, y0, cz + r * sa), (cx + r1 * ca, y1, cz + r1 * sa), (cx + r1 * cb, y1, cz + r1 * sb), (cx + r * cb, y0, cz + r * sb)]
            if r1 == 0:
                pts = [pts[0], pts[1], pts[3]]
                self.smooth(pts, [(ca, lean, sa), ((ca + cb) / 2, lean, (sa + sb) / 2), (cb, lean, sb)], color)
            else:
                self.smooth(pts, [(ca, lean, sa), (ca, lean, sa), (cb, lean, sb), (cb, lean, sb)], color)
        if r1 > 0:
            self.poly([(cx + r1 * math.cos(2 * math.pi * i / n), y1, cz + r1 * math.sin(2 * math.pi * i / n)) for i in range(n)], (0, 1, 0), top or color)

    def tube(self, p0, p1, r, color, n=10, caps=None):
        """A drum lying any way round, from p0 to p1."""
        p0, p1 = np.array(p0, float), np.array(p1, float)
        ax = unit(p1 - p0)
        side = unit(np.cross(ax, UP)) if abs(ax[1]) < 0.95 else np.array([1.0, 0, 0])
        over = np.cross(side, ax)
        ring = [math.cos(2 * math.pi * i / n) * side + math.sin(2 * math.pi * i / n) * over for i in range(n)]
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            self.smooth([p0 + r * a, p1 + r * a, p1 + r * b, p0 + r * b], [a, a, b, b], color)
        self.poly([p0 + r * a for a in ring], -ax, caps or color)
        self.poly([p1 + r * a for a in ring], ax, caps or color)


class Wall:
    """
    One upright side of a building, to put windows, doors and signs on. Places on it are given
    as how far along it (from its left end, seen from outside), how high, and how far out from it.
    """

    def __init__(self, solid, origin, along, out, length, height):
        self.s = solid
        self.o = np.array(origin, float)
        self.u = np.array(along, float)
        self.n = np.array(out, float)
        self.length = length
        self.height = height

    def pt(self, a, v, out=0.0):
        return self.o + self.u * a + UP * v + self.n * out

    def rect(self, a0, a1, v0, v1, color, out=0.05):
        self.s.poly([self.pt(a0, v0, out), self.pt(a1, v0, out), self.pt(a1, v1, out), self.pt(a0, v1, out)], self.n, color)

    def slab(self, a0, a1, v0, v1, out, color, base=0.0, face=None, top=None):
        """A box standing out from the wall."""
        A = [self.pt(a0, v0, base), self.pt(a1, v0, base), self.pt(a1, v1, base), self.pt(a0, v1, base)]
        B = [self.pt(a0, v0, out), self.pt(a1, v0, out), self.pt(a1, v1, out), self.pt(a0, v1, out)]
        self.s.poly(B, self.n, face or color)
        self.s.poly([A[3], A[2], B[2], B[3]], UP, top or color)
        self.s.poly([A[0], A[1], B[1], B[0]], -UP, color)
        self.s.poly([A[0], A[3], B[3], B[0]], -self.u, color)
        self.s.poly([A[1], A[2], B[2], B[1]], self.u, color)
        if base > 0 or v1 > self.height + 0.01 or a0 < -0.2 or a1 > self.length + 0.2:
            # Its back shows: it stands clear of the wall, or rises above it, or runs past its end.
            self.s.poly(A, -self.n, color)

    def pane(self, a, v, w, h, glass=GLASS, frame=SLATE, t=0.13):
        """A window: its frame, and the glass a little in front."""
        self.rect(a, a + w, v, v + h, frame, 0.05)
        self.rect(a + t, a + w - t, v + t, v + h - t, glass, 0.1)

    def panes(self, v, w, h, n, a0=None, a1=None, glass=GLASS, frame=SLATE):
        """A row of windows spread evenly between a0 and a1."""
        a0 = 0.0 if a0 is None else a0
        a1 = self.length if a1 is None else a1
        step = (a1 - a0) / n
        for i in range(n):
            self.pane(a0 + step * (i + 0.5) - w / 2, v, w, h, glass, frame)

    def ribbon(self, v, h, a0=None, a1=None, glass=GLASS, frame=SLATE, posts=0):
        """A strip of glass along the wall, with upright posts across it if asked."""
        a0 = 0.5 if a0 is None else a0
        a1 = self.length - 0.5 if a1 is None else a1
        self.rect(a0, a1, v, v + h, frame, 0.05)
        self.rect(a0 + 0.12, a1 - 0.12, v + 0.12, v + h - 0.12, glass, 0.1)
        for i in range(1, posts + 1):
            a = a0 + (a1 - a0) * i / (posts + 1)
            self.rect(a - 0.07, a + 0.07, v, v + h, frame, 0.15)

    def door(self, a, w, h, color=DARK, frame=SLATE, v=0.0):
        self.rect(a - 0.13, a + w + 0.13, v, v + h + 0.13, frame, 0.05)
        self.rect(a, a + w, v, v + h, color, 0.1)

    def awning(self, a0, a1, v, depth, drop, colors, stripe=0.7):
        """A sloping shade over a shop front, in stripes of the colors given."""
        n = max(1, int(round((a1 - a0) / stripe)))
        slope = unit(self.n * drop + UP * depth)
        for i in range(n):
            b0, b1 = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
            col = colors[i % len(colors)]
            self.s.poly([self.pt(b0, v, 0.02), self.pt(b1, v, 0.02), self.pt(b1, v - drop, depth), self.pt(b0, v - drop, depth)], slope, col)
            self.s.poly([self.pt(b0, v - drop, depth), self.pt(b1, v - drop, depth), self.pt(b1, v - drop - 0.28, depth), self.pt(b0, v - drop - 0.28, depth)], self.n, col)
        for a, side in ((a0, -self.u), (a1, self.u)):
            self.s.poly([self.pt(a, v, 0.02), self.pt(a, v - drop, depth), self.pt(a, v - drop, 0.02)], side, colors[0])

    def balcony(self, a0, a1, v, depth=1.3, rail=1.0, color=WALL, rail_color=GLASS_PALE):
        """A balcony: its floor, and a rail round three sides."""
        self.slab(a0, a1, v - 0.18, v, depth, color)
        self.slab(a0, a1, v, v + rail, depth, rail_color, base=depth - 0.08)
        self.slab(a0, a0 + 0.08, v, v + rail, depth - 0.08, rail_color)
        self.slab(a1 - 0.08, a1, v, v + rail, depth - 0.08, rail_color)

    def sign(self, a0, a1, v0, v1, color, stripe=None, out=0.16):
        """A board on the wall, with a band of another color across it if asked."""
        self.slab(a0, a1, v0, v1, out, color)
        if stripe:
            mid, half = (v0 + v1) / 2, (v1 - v0) * 0.18
            self.rect(a0 + 0.25, a1 - 0.25, mid - half, mid + half, stripe, out + 0.05)


def walls(s, x0, x1, z0, z1, y0, y1):
    h = y1 - y0
    return {
        "F": Wall(s, (x1, y0, z0), (0, 0, 1), (1, 0, 0), z1 - z0, h),
        "B": Wall(s, (x0, y0, z1), (0, 0, -1), (-1, 0, 0), z1 - z0, h),
        "L": Wall(s, (x1, y0, z1), (-1, 0, 0), (0, 0, 1), x1 - x0, h),
        "R": Wall(s, (x0, y0, z0), (1, 0, 0), (0, 0, -1), x1 - x0, h),
    }


def block(s, x0, x1, z0, z1, y0, y1, wall=WALL, base=DARK, base_h=0.45, roof=ROOF):
    """The body of a building: four walls on a darker base, closed on top. Returns its walls: F (front), B, L and R."""
    s.box(x0, x1, y0, y1, z0, z1, wall, top=roof)
    if base:
        s.box(x0 - 0.07, x1 + 0.07, y0, y0 + base_h, z0 - 0.07, z1 + 0.07, base)
    return walls(s, x0, x1, z0, z1, y0, y1)


def flat_roof(s, x0, x1, z0, z1, y, rim=SLATE, over=0.15, h=0.45, w=0.35):
    """The raised edge round a flat roof, as the kits' buildings have."""
    s.box(x1 + over - w, x1 + over, y, y + h, z0 - over, z1 + over, rim)
    s.box(x0 - over, x0 - over + w, y, y + h, z0 - over, z1 + over, rim)
    s.box(x0 - over + w, x1 + over - w, y, y + h, z0 - over, z0 - over + w, rim)
    s.box(x0 - over + w, x1 + over - w, y, y + h, z1 + over - w, z1 + over, rim)


def gable(s, x0, x1, z0, z1, y, rise, ridge, color, wall=WALL, over=0.35, t=0.22, end=0.3):
    """A roof of two slopes, with its ridge along the x or the z axis."""
    if ridge == "z":
        lo, hi, a0, a1 = x0, x1, z0, z1
    else:
        lo, hi, a0, a1 = z0, z1, x0, x1
    mid = (lo + hi) / 2
    slope = rise / (mid - lo)
    s.prism([(lo, y), (hi, y), (mid, y + rise)], a0, a1, ridge, None, caps=wall, colors=[None, None, None])
    s.prism([(lo - over, y - over * slope), (mid, y + rise), (mid, y + rise + t), (lo - over, y - over * slope + t)], a0 - end, a1 + end, ridge, color)
    s.prism([(hi + over, y - over * slope), (mid, y + rise), (mid, y + rise + t), (hi + over, y - over * slope + t)], a0 - end, a1 + end, ridge, color)


def hip(s, x0, x1, z0, z1, y, rise, color, over=0.4):
    """A roof sloping on all four sides, with a short ridge along its longer way."""
    x0, x1, z0, z1 = x0 - over, x1 + over, z0 - over, z1 + over
    half = min(x1 - x0, z1 - z0) / 2
    top = y + rise
    if x1 - x0 >= z1 - z0:
        a, b = (x0 + half, top, (z0 + z1) / 2), (x1 - half, top, (z0 + z1) / 2)
        s.poly([(x0, y, z0), (x1, y, z0), b, a], (0, half, -rise), color)
        s.poly([(x0, y, z1), (x1, y, z1), b, a], (0, half, rise), color)
        s.poly([(x0, y, z0), (x0, y, z1), a], (-rise, half, 0), color)
        s.poly([(x1, y, z0), (x1, y, z1), b], (rise, half, 0), color)
    else:
        a, b = ((x0 + x1) / 2, top, z0 + half), ((x0 + x1) / 2, top, z1 - half)
        s.poly([(x0, y, z0), (x0, y, z1), b, a], (-rise, half, 0), color)
        s.poly([(x1, y, z0), (x1, y, z1), b, a], (rise, half, 0), color)
        s.poly([(x0, y, z0), (x1, y, z0), a], (0, half, -rise), color)
        s.poly([(x0, y, z1), (x1, y, z1), b], (0, half, rise), color)
    s.poly([(x0, y, z0), (x0, y, z1), (x1, y, z1), (x1, y, z0)], (0, -1, 0), color)


def sawtooth(s, x0, x1, z0, z1, y, teeth, rise, roof=SLATE, glass=GLASS, wall=WALL):
    """A factory roof: a row of slopes, each with a wall of glass on its steep side. The teeth run along x."""
    w = (x1 - x0) / teeth
    for i in range(teeth):
        a = x0 + w * i
        s.prism([(a, y), (a + w, y), (a, y + rise)], z0, z1, "z", roof, caps=wall, colors=[None, roof, glass])


def ac(s, x, z, y, w=1.4, d=1.0, h=0.8):
    """A cooling unit on a roof."""
    s.box(x - w / 2, x + w / 2, y, y + h, z - d / 2, z + d / 2, SLATE_PALE, top=SLATE_MID)
    s.cyl(x, z, min(w, d) * 0.32, y + h, y + h + 0.06, DARK, n=8)


def vent(s, x, z, y, r=0.25, h=0.7):
    s.cyl(x, z, r, y, y + h, SLATE_PALE, n=8, top=DARK)


def stack(s, x, z, y, h, r=0.9, bands=2):
    """A factory chimney, like the kits': pale, narrowing, with amber bands and a dark mouth."""
    top = r * 0.72
    s.cyl(x, z, r * 1.25, y, y + h * 0.08, SLATE, n=12)
    s.cyl(x, z, r, y + h * 0.08, y + h, WALL_LOW, n=12, r1=top, top=DARK)
    for i in range(bands):
        f = 0.62 + 0.16 * i
        rr = r + (top - r) * f + 0.06
        s.cyl(x, z, rr, y + h * (0.08 + 0.92 * f), y + h * (0.08 + 0.92 * (f + 0.08)), AMBER, n=12, r1=rr - (r - top) * 0.08)
    s.cyl(x, z, top + 0.1, y + h, y + h + 0.25, DARK, n=12, top=ROOF)


def bush(s, x, z, r=0.6, h=0.8, color=GREEN_DARK, y=0.0):
    s.cyl(x, z, r * 0.75, y, y + h * 0.5, color, n=7, r1=r)
    s.cyl(x, z, r, y + h * 0.5, y + h, color, n=7, r1=r * 0.45, top=color)


def tree(s, x, z, h=5.0, color=GREEN, y=0.0):
    s.cyl(x, z, h * 0.04, y, y + h * 0.4, WOOD, n=6)
    r = h * 0.26
    s.cyl(x, z, r * 0.6, y + h * 0.3, y + h * 0.55, color, n=8, r1=r)
    s.cyl(x, z, r, y + h * 0.55, y + h * 0.8, color, n=8, r1=r * 0.75)
    s.cyl(x, z, r * 0.75, y + h * 0.8, y + h, color, n=8, r1=r * 0.2, top=color)


def planter(s, x0, x1, z0, z1, y=0.0, plants=True):
    """A raised bed with bushes in it."""
    s.box(x0, x1, y, y + 0.45, z0, z1, SLATE, top=BRICK)
    if plants:
        long_x = x1 - x0 >= z1 - z0
        n = max(1, int((x1 - x0 if long_x else z1 - z0) / 1.6))
        for i in range(n):
            f = (i + 0.5) / n
            bx, bz = (x0 + (x1 - x0) * f, (z0 + z1) / 2) if long_x else ((x0 + x1) / 2, z0 + (z1 - z0) * f)
            bush(s, bx, bz, 0.5, 0.75, GREEN, y + 0.4)


def car(s, x, z, color, along_x=True):
    """A parked car: a body and a cabin."""
    l, w = 4.3, 1.8
    hx, hz = (l / 2, w / 2) if along_x else (w / 2, l / 2)
    s.box(x - hx, x + hx, 0.18, 0.85, z - hz, z + hz, color)
    cx, cz = (l * 0.24, w * 0.44) if along_x else (w * 0.44, l * 0.24)
    ox, oz = (-0.25, 0) if along_x else (0, -0.25)
    s.box(x + ox - cx, x + ox + cx, 0.85, 1.38, z + oz - cz, z + oz + cz, DARK, top=color)


def parking(s, x0, x1, z0, z1, stalls, along_z=True, cars=(), asphalt=True):
    """Stalls marked on asphalt, side by side along z (or x), with cars in some of them."""
    if asphalt:
        s.flat(x0, x1, z0, z1, ASPHALT, 0.04)
    for i in range(stalls + 1):
        if along_z:
            z = z0 + (z1 - z0) * i / stalls
            s.flat(x0 + 0.3, x1 - 0.3, z - 0.07, z + 0.07, LINE, 0.09)
        else:
            x = x0 + (x1 - x0) * i / stalls
            s.flat(x - 0.07, x + 0.07, z0 + 0.3, z1 - 0.3, LINE, 0.09)
    for i, slot in enumerate(cars):
        f = (slot + 0.5) / stalls
        if along_z:
            car(s, (x0 + x1) / 2, z0 + (z1 - z0) * f, CAR_COLORS[(slot * 7 + i) % len(CAR_COLORS)], True)
        else:
            car(s, x0 + (x1 - x0) * f, (z0 + z1) / 2, CAR_COLORS[(slot * 7 + i) % len(CAR_COLORS)], False)


def pylon(s, x, z, h, color, stripe=LINE, wide_z=True, w=2.6, board=1.8):
    """A sign on a post by the road."""
    s.box(x - 0.14, x + 0.14, 0, h - board, z - 0.14, z + 0.14, SLATE)
    hx, hz = (0.16, w / 2) if wide_z else (w / 2, 0.16)
    s.box(x - hx, x + hx, h - board, h, z - hz, z + hz, color)
    m = h - board * 0.5
    if wide_z:
        s.box(x - hx - 0.04, x + hx + 0.04, m - board * 0.16, m + board * 0.16, z - hz + 0.25, z + hz - 0.25, stripe)
    else:
        s.box(x - hx + 0.25, x + hx - 0.25, m - board * 0.16, m + board * 0.16, z - hz - 0.04, z + hz + 0.04, stripe)


# ---------------------------------------------------------------------------------- homes

def rowhouse(s, x0, x1, z0, z1, floors, wall, door, bay=False, fh=3.0, roof="flat", trim=SLATE, ends=""):
    """One house of a row: a stoop up to its door, a window beside it, two to a floor above."""
    stoop = 0.75
    h = stoop + floors * fh
    w = block(s, x0, x1, z0, z1, 0, h, wall, base=DARK, base_h=stoop)
    F, B = w["F"], w["B"]
    width = z1 - z0
    da, dw = 0.55, 1.1
    F.door(da, dw, 2.2, door, v=stoop)
    zc = z0 + da + dw / 2
    s.box(x1, x1 + 1.0, 0, stoop, zc - 0.8, zc + 0.8, CONCRETE)
    s.box(x1 + 1.0, x1 + 1.45, 0, stoop * 0.5, zc - 0.8, zc + 0.8, CONCRETE)
    wa = da + dw + 0.55
    ww = width - wa - 0.5
    if bay:
        F.slab(wa - 0.15, wa + ww + 0.15, stoop + 0.5, stoop + fh * (floors - 1) + 2.5, 0.7, wall, top=trim)
        for f in range(floors):
            F.rect(wa, wa + ww, stoop + f * fh + 0.85, stoop + f * fh + 2.35, SLATE, 0.75)
            F.rect(wa + 0.13, wa + ww - 0.13, stoop + f * fh + 0.98, stoop + f * fh + 2.22, GLASS, 0.8)
    else:
        F.pane(wa, stoop + 0.85, ww, 1.5)
    for f in range(1, floors):
        if bay:
            F.pane(da - 0.1, stoop + f * fh + 0.85, dw + 0.2, 1.5)
        else:
            F.panes(stoop + f * fh + 0.85, 1.05, 1.5, 2, 0.3, width - 0.3)
    for f in range(floors):
        B.panes(stoop + f * fh + 0.85, 1.05, 1.5, 2, 0.3, width - 0.3)
        for key in ends:
            w[key].panes(stoop + f * fh + 0.85, 1.05, 1.5, 2, 1.2, w[key].length - 1.2)
    if roof == "flat":
        F.slab(-0.05, width + 0.05, h - 0.3, h + 0.12, 0.3, trim)
        flat_roof(s, x0, x1, z0, z1, h, rim=trim, over=0.0, h=0.4, w=0.3)
        s.box(x0 + 1.0, x0 + 1.7, h, h + 1.3, z1 - 0.75, z1 - 0.1, BRICK, top=DARK)
    else:
        gable(s, x0, x1, z0, z1, h, width * 0.42, "x", roof, wall=wall, over=0.2, end=0.35)
        F.pane(width / 2 - 0.45, h + 0.25, 0.9, 0.9)
        s.box(x0 + 1.0, x0 + 1.6, h, h + width * 0.42 + 0.7, z0 + 0.5, z0 + 1.1, BRICK, top=DARK)
    return w


def townhouses(s):
    """Two tall narrow houses joined side by side, each with steps up to its door."""
    rowhouse(s, -4.5, 3.3, -5.6, 0, 3, BRICK, GREEN_DARK, bay=True, ends="R")
    rowhouse(s, -4.5, 3.3, 0, 5.6, 3, CREAM, SLATE, fh=3.15, ends="L")
    planter(s, 3.5, 4.4, -2.9, -0.5)
    planter(s, 3.5, 4.4, 2.7, 5.1)


def cottage_row(s):
    """Three small gabled houses in a row, gable ends to the street."""
    for i, (wall, door) in enumerate(((SAGE, BRICK), (WALL, GREEN_DARK), (CREAM, SLATE))):
        z0 = -6.3 + 4.2 * i
        rowhouse(s, -4.3, 3.2, z0, z0 + 4.2, 2, wall, door, fh=2.8, roof=SLATE, ends="R" if i == 0 else "L" if i == 2 else "")
    for z in (-4.0, 0.2, 4.4):
        bush(s, 4.2, z + 1.3, 0.5, 0.7, GREEN)


def terrace(s):
    """A long row of town houses, each a different color and a little different in height."""
    looks = ((BRICK, DARK, True, 3.0), (CREAM, GREEN_DARK, False, 3.1), (SAGE, BRICK, True, 2.95), (WALL, SLATE, False, 3.1), (SKY, DARK, True, 3.0))
    for i, (wall, door, bay, fh) in enumerate(looks):
        z0 = -13.0 + 5.2 * i
        rowhouse(s, -5.0, 3.6, z0, z0 + 5.2, 3, wall, door, bay=bay, fh=fh, ends="R" if i == 0 else "L" if i == 4 else "")
    for i in range(5):
        z0 = -13.0 + 5.2 * i
        s.flat(-9.0, -5.0, z0 + 0.3, z0 + 4.9, LAWN, 0.05)
        s.box(-9.1, -5.0, 0, 1.2, z0 - 0.05, z0 + 0.05, WOOD)
    s.box(-9.1, -5.0, 0, 1.2, 12.95, 13.05, WOOD)
    s.box(-9.15, -9.05, 0, 1.2, -13.0, 13.0, WOOD)


def apartments(s):
    """A four-floor block of flats with balconies, and a stair in the middle behind glass."""
    floors, fh, base = 4, 3.0, 0.5
    h = base + floors * fh
    w = block(s, -6.0, 5.0, -11.0, 11.0, 0, h, WALL, base_h=base)
    F, B, L, R = w["F"], w["B"], w["L"], w["R"]
    # The stair, standing a little forward, glass from top to bottom.
    F.slab(9.3, 12.7, 0, h + 0.9, 0.8, SLATE_PALE, top=ROOF)
    F.rect(10.2, 11.8, 2.9, h + 0.2, SLATE, 0.85)
    F.rect(10.33, 11.67, 3.03, h + 0.07, GLASS, 0.9)
    F.rect(10.25, 11.75, 0, 2.5, DARK, 0.86)
    F.slab(9.6, 12.4, 2.6, 2.8, 2.2, SLATE)
    for f in range(floors):
        v = base + f * fh
        for a0 in (0.9, 5.1, 13.3, 17.5):
            F.door(a0 + 0.3, 1.5, 2.2, GLASS, v=v + 0.05)
            F.pane(a0 + 2.2, v + 0.9, 1.2, 1.35)
            if f > 0:
                F.balcony(a0, a0 + 3.6, v, 1.4, 1.0, WALL, SLATE)
        B.panes(v + 0.9, 1.3, 1.4, 8, 0.6, 21.4)
        L.panes(v + 0.9, 1.3, 1.4, 3)
        R.panes(v + 0.9, 1.3, 1.4, 3)
    F.awning(1.0, 4.4, base + 2.75, 1.3, 0.45, (GREEN, WALL))
    F.awning(17.6, 21.0, base + 2.75, 1.3, 0.45, (GREEN, WALL))
    flat_roof(s, -6.0, 5.0, -11.0, 11.0, h)
    ac(s, -3.0, -6.0, h)
    ac(s, -3.0, 6.0, h)
    s.box(-4.5, -1.5, h, h + 2.4, -1.6, 1.6, SLATE_PALE, top=ROOF)
    planter(s, 5.3, 6.3, -9.8, -2.2)
    planter(s, 5.3, 6.3, 2.2, 9.8)


def court(s):
    """Three floors of flats round a green court that opens to the street."""
    floors, fh, base = 3, 3.0, 0.5
    h = base + floors * fh
    parts = ((-11.0, -4.0, -12.5, 12.5), (-4.0, 8.5, -12.5, -6.0), (-4.0, 8.5, 6.0, 12.5))
    for i, (x0, x1, z0, z1) in enumerate(parts):
        w = block(s, x0, x1, z0, z1, 0, h, CREAM if i else WALL, base_h=base)
        for f in range(floors):
            v = base + f * fh + 0.9
            for key in "FBLR":
                wall = w[key]
                n = max(1, int(wall.length / 3.0))
                wall.panes(v, 1.25, 1.4, n)
        flat_roof(s, x0, x1, z0, z1, h, rim=BRICK if i else SLATE)
    back = walls(s, -11.0, -4.0, -6.0, 6.0, 0, h)["F"]
    back.door(5.2, 1.6, 2.3, DARK)
    back.slab(4.6, 7.4, 2.6, 2.8, 1.8, SLATE)
    for f in range(1, floors):
        back.balcony(0.6, 4.2, base + f * fh, 1.3, 1.0, WALL, SLATE)
        back.balcony(7.8, 11.4, base + f * fh, 1.3, 1.0, WALL, SLATE)
    s.flat(-4.0, 8.5, -6.0, 6.0, LAWN, 0.05)
    s.flat(-4.0, 9.5, -0.9, 0.9, CONCRETE, 0.09)
    tree(s, 3.0, -3.4, 5.5)
    tree(s, 3.5, 3.4, 4.8, GREEN_DARK)
    bush(s, -2.0, -4.2)
    bush(s, -1.6, 4.3)
    ac(s, -7.5, -8.0, h)
    ac(s, -7.5, 8.0, h)


def walkup(s):
    """Flats on one square: five floors, two to a floor each with its balcony, the stair in the middle behind glass.
    What a house grows into at last, once the people in it have been getting about well for a good while."""
    floors, fh, base = 5, 3.0, 0.5
    h = base + floors * fh
    w = block(s, -4.6, 3.4, -5.6, 5.6, 0, h, CREAM, base_h=base)
    F, B, L, R = w["F"], w["B"], w["L"], w["R"]
    F.slab(4.3, 6.9, 0, h + 0.8, 0.7, SLATE_PALE, top=ROOF)
    F.rect(4.9, 6.3, 2.9, h + 0.1, SLATE, 0.75)
    F.rect(5.03, 6.17, 3.03, h - 0.03, GLASS, 0.8)
    F.rect(4.95, 6.25, 0, 2.5, DARK, 0.76)
    F.slab(4.5, 6.7, 2.6, 2.8, 1.8, SLATE)
    for f in range(floors):
        v = base + f * fh
        for a0 in (0.45, 7.35):
            F.door(a0 + 0.2, 1.3, 2.2, GLASS, v=v + 0.05)
            F.pane(a0 + 1.9, v + 0.9, 1.1, 1.35)
            if f > 0:
                F.balcony(a0, a0 + 3.4, v, 1.2, 1.0, WALL, SLATE)
        B.panes(v + 0.9, 1.2, 1.4, 4, 0.6, 10.6)
        L.panes(v + 0.9, 1.2, 1.4, 2)
        R.panes(v + 0.9, 1.2, 1.4, 2)
    flat_roof(s, -4.6, 3.4, -5.6, 5.6, h, rim=BRICK)
    ac(s, -2.6, -3.0, h)
    s.box(-3.6, -1.4, h, h + 2.2, 0.8, 3.6, SLATE_PALE, top=ROOF)
    planter(s, 3.7, 4.6, -5.3, -1.7)
    planter(s, 3.7, 4.6, 1.7, 5.3)


def point_block(s):
    """A slim brick block of flats on one square: six floors of windows in bands, on a glazed ground floor."""
    floors, fh, ground = 6, 3.0, 3.6
    top = ground + floors * fh
    g = block(s, -4.4, 3.6, -5.0, 5.0, 0, ground, WALL_LOW, base_h=0.5, roof=CONCRETE)
    g["F"].ribbon(0.7, 2.4, 0.8, 9.2, GLASS, SLATE, posts=3)
    g["F"].door(4.1, 1.8, 2.6, DARK)
    g["F"].slab(3.2, 6.8, 2.9, 3.15, 2.0, BRICK)
    t = block(s, -4.4, 3.6, -5.0, 5.0, ground, top, BRICK, base=None)
    for key in "FB":
        wall = t[key]
        wall.slab(-0.08, 1.3, 0, top - ground + 0.9, 0.35, WALL, top=ROOF)
        wall.slab(8.7, 10.08, 0, top - ground + 0.9, 0.35, WALL, top=ROOF)
        tower_floors(wall, 0, floors, fh, 1.7, 8.3)
    for f in range(1, floors):
        t["F"].balcony(3.2, 6.8, f * fh + 0.1, 1.1, 1.0, WALL, SLATE)
    tower_floors(t["L"], 0, floors, fh, 1.0, 7.0)
    tower_floors(t["R"], 0, floors, fh, 1.0, 7.0)
    flat_roof(s, -4.4, 3.6, -5.0, 5.0, top)
    s.box(-2.6, 0.2, top, top + 2.6, -1.6, 1.6, SLATE_PALE, top=ROOF)
    ac(s, 1.8, -3.0, top)
    bush(s, 4.3, -3.6, 0.5, 0.7, GREEN_DARK)
    bush(s, 4.3, 3.6, 0.5, 0.7, GREEN_DARK)


def midrise(s):
    """Eight floors of flats on two squares, a balcony to every one, and two stairs behind glass."""
    floors, fh, base = 8, 3.0, 0.5
    h = base + floors * fh
    w = block(s, -6.5, 5.0, -12.0, 12.0, 0, h, SKY, base_h=base)
    F, B, L, R = w["F"], w["B"], w["L"], w["R"]
    for a in (6.4, 15.0):
        F.slab(a - 0.1, a + 2.7, 0, h + 0.9, 0.8, WALL, top=ROOF)
        F.rect(a + 0.6, a + 2.0, 2.9, h + 0.2, SLATE, 0.85)
        F.rect(a + 0.73, a + 1.87, 3.03, h + 0.07, GLASS, 0.9)
        F.rect(a + 0.65, a + 1.95, 0, 2.5, DARK, 0.86)
    for f in range(floors):
        v = base + f * fh
        for a0 in (0.8, 9.6, 18.4):
            F.door(a0 + 0.3, 1.5, 2.2, GLASS, v=v + 0.05)
            F.pane(a0 + 2.4, v + 0.9, 1.3, 1.35)
            if f > 0:
                F.balcony(a0, a0 + 4.6, v, 1.4, 1.0, WALL, SLATE)
        B.panes(v + 0.9, 1.3, 1.4, 9, 0.6, 23.4)
        L.panes(v + 0.9, 1.3, 1.4, 3)
        R.panes(v + 0.9, 1.3, 1.4, 3)
    F.awning(6.5, 8.9, base + 2.75, 1.3, 0.45, (AMBER, WALL))
    F.awning(15.1, 17.5, base + 2.75, 1.3, 0.45, (AMBER, WALL))
    flat_roof(s, -6.5, 5.0, -12.0, 12.0, h)
    ac(s, -3.5, -7.0, h)
    ac(s, -3.5, 7.0, h)
    s.box(-5.0, -1.8, h, h + 2.6, -1.8, 1.8, SLATE_PALE, top=ROOF)
    planter(s, 5.3, 6.3, -11.0, -6.0)
    planter(s, 5.3, 6.3, 6.0, 11.0)


def twin_blocks(s):
    """Two seven-floor blocks of flats on two squares, joined by a stair of glass."""
    floors, fh, base = 7, 3.0, 0.5
    h = base + floors * fh
    for i, (z0, z1, wall) in enumerate(((-13.0, -2.0, CREAM), (2.0, 13.0, SAGE))):
        w = block(s, -6.0, 5.0, z0, z1, 0, h, wall, base_h=base)
        F = w["F"]
        for f in range(floors):
            v = base + f * fh
            F.door(1.0, 1.5, 2.2, GLASS, v=v + 0.05)
            F.pane(3.1, v + 0.9, 1.3, 1.35)
            F.pane(6.6, v + 0.9, 1.3, 1.35)
            F.pane(8.9, v + 0.9, 1.3, 1.35)
            if f > 0:
                F.balcony(0.6, 4.8, v, 1.4, 1.0, WALL, SLATE)
            w["B"].panes(v + 0.9, 1.3, 1.4, 4, 0.6, 10.4)
            w["L" if i else "R"].panes(v + 0.9, 1.3, 1.4, 3)
        flat_roof(s, -6.0, 5.0, z0, z1, h, rim=BRICK if i else SLATE)
        ac(s, -3.0, (z0 + z1) / 2, h)
    link = block(s, -4.0, 3.4, -2.0, 2.0, 0, h + 1.2, SLATE_PALE, base=None)
    link["F"].rect(0.5, 3.5, 2.9, h + 0.8, SLATE, 0.08)
    link["F"].rect(0.65, 3.35, 3.05, h + 0.65, GLASS, 0.12)
    link["F"].door(1.1, 1.8, 2.5, DARK)
    link["F"].slab(0.4, 3.6, 2.7, 2.9, 1.8, BRICK)
    link["B"].rect(0.65, 3.35, 3.05, h + 0.65, GLASS, 0.12)
    planter(s, 5.3, 6.3, -12.0, -7.0)
    planter(s, 5.3, 6.3, 7.0, 12.0)


def tower_floors(wall, y0, floors, fh, a0=None, a1=None, glass=GLASS):
    for f in range(floors):
        wall.ribbon(y0 + f * fh + 0.85, 1.6, a0, a1, glass)


def condo_tower(s):
    """A tall block of homes on a wide ground floor, a balcony to every floor front and back."""
    floors, fh, pod = 18, 3.0, 4.6
    p = block(s, -13.0, 13.0, -13.0, 13.0, 0, pod, WALL_LOW, base_h=0.6, roof=CONCRETE)
    p["F"].ribbon(0.8, 3.0, 2.0, 24.0, GLASS, SLATE, posts=7)
    p["F"].door(11.8, 2.4, 2.9, DARK)
    p["F"].slab(10.5, 15.5, 3.3, 3.6, 3.0, BRICK)
    p["L"].ribbon(0.8, 3.0, 2.0, 16.0, GLASS, SLATE, posts=4)
    p["R"].ribbon(0.8, 3.0, 2.0, 16.0, GLASS, SLATE, posts=4)
    p["B"].door(4.0, 5.0, 3.0, DARK)
    flat_roof(s, -13.0, 13.0, -13.0, 13.0, pod, h=0.5)
    for x0, x1, z0, z1 in ((9.6, 12.2, -12.2, 12.2), (-12.2, 9.4, 9.6, 12.2), (-12.2, 9.4, -12.2, -9.6)):
        s.flat(x0, x1, z0, z1, LAWN, pod + 0.08)
    for z in (-10.9, -5.0, 5.0, 10.9):
        bush(s, 10.9, z, 0.7, 0.9, GREEN_DARK, pod)
    top = pod + floors * fh
    t = block(s, -9.0, 9.0, -9.0, 9.0, pod, top, WALL, base=None)
    for key in "FB":
        wall = t[key]
        wall.slab(-0.1, 2.6, 0, top - pod + 1.2, 0.5, BRICK, top=ROOF)
        wall.slab(15.4, 18.1, 0, top - pod + 1.2, 0.5, BRICK, top=ROOF)
        for f in range(floors):
            v = f * fh
            wall.ribbon(v + 0.3, 2.2, 3.2, 14.8, GLASS)
            wall.balcony(3.0, 15.0, v + 0.12, 1.5, 1.05)
    tower_floors(t["L"], 0, floors, fh, 1.2, 16.8)
    tower_floors(t["R"], 0, floors, fh, 1.2, 16.8)
    flat_roof(s, -9.0, 9.0, -9.0, 9.0, top)
    s.box(-4.0, 4.0, top, top + 3.4, -4.5, 4.5, SLATE_PALE, top=ROOF)
    ac(s, 6.2, -5.5, top, 2.0, 1.4, 1.0)
    ac(s, 6.2, 5.5, top, 2.0, 1.4, 1.0)
    s.cyl(-6.3, 0, 1.3, top, top + 2.4, WALL_LOW, n=10, top=SLATE)


def slab_tower(s):
    """A long thin block of homes: balconies the whole length of every floor, cut up by fins."""
    floors, fh, ground = 14, 3.0, 4.2
    top = ground + floors * fh
    w = block(s, -7.0, 6.0, -15.0, 15.0, 0, top, WALL, base_h=0.6)
    F, B, L, R = w["F"], w["B"], w["L"], w["R"]
    F.ribbon(0.8, 2.9, 1.0, 29.0, GLASS, SLATE, posts=9)
    F.door(13.8, 2.4, 2.9, DARK)
    F.slab(12.5, 17.5, 3.3, 3.6, 2.6, SAGE)
    for f in range(floors):
        v = ground + f * fh
        F.ribbon(v + 0.25, 2.2, 0.4, 29.6, GLASS)
        F.slab(0, 30.0, v - 0.18, v, 1.5, WALL)
        F.slab(0, 30.0, v, v + 1.0, 1.5, GLASS_PALE, base=1.42)
        B.ribbon(v + 0.9, 1.5, 0.8, 12.4, GLASS)
        B.ribbon(v + 0.9, 1.5, 17.6, 29.2, GLASS)
        L.pane(5.3, v + 0.9, 2.4, 1.5)
        R.pane(5.3, v + 0.9, 2.4, 1.5)
    for a in (0, 6, 12, 18, 24, 29.75):
        F.slab(a, a + 0.25, ground - 0.18, top + 0.5, 1.56, WALL)
    for wall in (L, R):
        wall.rect(0.8, 4.2, ground, top - 0.4, SAGE, 0.06)
        wall.rect(8.8, 12.2, ground, top - 0.4, SAGE, 0.06)
    # The stair and lifts, standing out at the back.
    B.slab(12.8, 17.2, 0, top + 2.6, 2.2, SLATE_PALE, top=ROOF)
    B.rect(14.2, 15.8, 1.0, top + 1.6, GLASS, 2.26)
    flat_roof(s, -7.0, 6.0, -15.0, 15.0, top)
    for z in (-10.0, -4.0, 4.0, 10.0):
        ac(s, -1.0, z, top, 2.0, 1.4, 1.0)
    s.cyl(2.0, -12.0, 1.4, top + 1.0, top + 3.4, WOOD, n=10, top=SLATE)
    for dx, dz in ((-0.9, -0.9), (0.9, -0.9), (-0.9, 0.9), (0.9, 0.9)):
        s.box(2.0 + dx - 0.1, 2.0 + dx + 0.1, top, top + 1.0, -12.0 + dz - 0.1, -12.0 + dz + 0.1, DARK)
    s.flat(6.6, 9.5, -15.0, -3.0, LAWN, 0.05)
    s.flat(6.6, 9.5, 3.0, 15.0, LAWN, 0.05)
    tree(s, 8.4, -11.0, 5.5)
    tree(s, 8.4, 11.0, 5.0, GREEN_DARK)


def twin_towers(s):
    """Two towers of homes, one taller, on a shared base with a swimming pool on its roof."""
    pod = 6.4
    p = block(s, -10.0, 10.0, -17.0, 17.0, 0, pod, WALL_LOW, base_h=0.6, roof=CREAM)
    p["F"].ribbon(0.8, 2.6, 1.5, 32.5, GLASS, SLATE, posts=11)
    p["F"].ribbon(3.9, 1.6, 1.5, 32.5, GLASS, SLATE, posts=11)
    p["F"].door(15.8, 2.4, 2.9, DARK)
    p["F"].slab(14.5, 19.5, 3.3, 3.6, 2.6, GREEN_DARK)
    p["B"].ribbon(3.9, 1.6, 1.5, 32.5, GLASS, SLATE, posts=11)
    p["B"].door(4.0, 5.0, 3.0, DARK)
    for key in "LR":
        p[key].ribbon(0.8, 2.6, 1.5, 18.5, GLASS, SLATE, posts=5)
        p[key].ribbon(3.9, 1.6, 1.5, 18.5, GLASS, SLATE, posts=5)
    flat_roof(s, -10.0, 10.0, -17.0, 17.0, pod, h=0.5)
    # The pool, between the towers.
    s.box(-5.5, 6.5, pod, pod + 0.25, -3.6, 3.6, WALL)
    s.flat(-4.8, 5.8, -2.9, 2.9, WATER, pod + 0.3)
    for x in (-3.5, -1.0, 1.5, 4.0):
        s.box(x, x + 1.8, pod, pod + 0.3, 3.9, 4.6, AMBER if x < 0 or x > 3 else RED)
    planter(s, 7.6, 9.2, -3.4, 3.4, pod)
    for (z0, z1, floors, accent) in ((-16.0, -5.0, 16, GREEN_DARK), (5.0, 16.0, 12, BRICK)):
        top = pod + floors * 3.0
        t = block(s, -7.0, 7.0, z0, z1, pod, top, WALL, base=None)
        for key in "FBLR":
            wall = t[key]
            tower_floors(wall, 0, floors, 3.0, 1.0, wall.length - 1.0)
        for f in range(floors):
            t["F"].balcony(1.2, 9.8, f * 3.0 + 0.6, 1.3, 1.0)
        t["F"].slab(-0.1, 0.9, 0, top - pod + 1.5, 0.45, accent, top=ROOF)
        t["B"].slab(-0.1, 0.9, 0, top - pod + 1.5, 0.45, accent, top=ROOF)
        flat_roof(s, -7.0, 7.0, z0, z1, top)
        s.box(-3.0, 3.0, top, top + 3.0, z0 + 2.5, z1 - 2.5, accent, top=ROOF)
        ac(s, 5.0, (z0 + z1) / 2, top, 1.8, 1.4, 1.0)


def terraces(s):
    """Homes that step back floor by floor, each with a planted terrace on the roof below."""
    fh = 3.1
    steps = ((12.0, 3), (8.0, 2), (4.0, 2), (0.0, 1))
    y = 0.0
    first = True
    for front, floors in steps:
        top = y + floors * fh + (0.5 if first else 0)
        w = block(s, -12.0, front, -14.0, 14.0, y, top, WALL if first else CREAM, base=DARK if first else None, base_h=0.6, roof=CONCRETE)
        for f in range(floors):
            v = (0.5 if first else 0) + f * fh
            w["F"].ribbon(v + 0.5, 2.1, 0.8, 27.2, GLASS, SLATE, posts=8)
            w["B"].ribbon(v + 0.9, 1.5, 0.8, 27.2, GLASS)
            w["L"].ribbon(v + 0.9, 1.5, 0.8, w["L"].length - 0.8, GLASS)
            w["R"].ribbon(v + 0.9, 1.5, 0.8, w["R"].length - 0.8, GLASS)
        if first:
            w["F"].door(12.8, 2.4, 2.8, DARK)
            w["F"].slab(11.5, 16.5, 3.2, 3.5, 2.4, BRICK)
        # The terrace on top of this step, in front of the next: a rail and a strip of planting.
        s.box(front - 0.35, front, top, top + 1.0, -14.0, 14.0, GLASS_PALE)
        s.box(front - 1.5, front - 0.5, top, top + 0.4, -13.4, 13.4, CONCRETE, top=GREEN_DARK)
        for z in (-11.0, -5.5, 0.0, 5.5, 11.0):
            bush(s, front - 1.0, z, 0.55, 0.8, GREEN, top + 0.35)
        for z0 in (-14.0, 13.65):
            s.box(-12.0, front, top, top + 0.45, z0, z0 + 0.35, SLATE)
        s.box(-12.0, -11.65, top, top + 0.45, -14.0, 14.0, SLATE)
        y = top
        first = False
    s.box(-10.0, -4.0, y, y + 2.6, -4.0, 4.0, SLATE_PALE, top=ROOF)
    ac(s, -8.0, -9.0, y, 2.0, 1.4, 1.0)
    ac(s, -8.0, 9.0, y, 2.0, 1.4, 1.0)
    tree(s, 14.5, -10.0, 5.5)
    tree(s, 14.5, 10.0, 5.0, GREEN_DARK)


# ---------------------------------------------------------------------------------- shops and offices

def canopy(s, x0, x1, z0, z1, y, color=WALL, band=RED, posts=(), thick=0.6):
    """A flat roof on posts, such as stands over the pumps of a gas station."""
    s.box(x0, x1, y, y + thick, z0, z1, color, top=WALL_LOW, bottom=True)
    if band:
        s.box(x0 - 0.05, x1 + 0.05, y + thick * 0.3, y + thick * 0.75, z0 - 0.05, z1 + 0.05, band)
    for px, pz in posts:
        s.box(px - 0.2, px + 0.2, 0, y, pz - 0.2, pz + 0.2, SLATE_PALE)


def pump(s, x, z, color=RED):
    s.box(x - 0.32, x + 0.32, 0.18, 1.75, z - 0.5, z + 0.5, WALL, top=color)
    s.box(x - 0.35, x + 0.35, 1.05, 1.5, z - 0.38, z + 0.38, DARK)
    s.box(x - 0.36, x + 0.36, 0.3, 0.55, z - 0.5, z + 0.5, color)


def shop_front(wall, a0, a1, top, awning, sign, door=DARK, v=0.0):
    """One shop of a row: a window and a door, a striped shade over them and a board for its name."""
    w = a1 - a0
    wall.rect(a0 + 0.4, a1 - 1.9, v + 0.5, v + 2.5, SLATE, 0.05)
    wall.rect(a0 + 0.53, a1 - 2.03, v + 0.63, v + 2.37, GLASS, 0.1)
    wall.door(a1 - 1.6, 1.1, 2.3, door, v=v)
    wall.awning(a0 + 0.2, a1 - 0.2, v + 3.15, 1.2, 0.45, awning)
    wall.sign(a0 + 0.5, a1 - 0.5, v + 3.35, top - 0.25, sign, LINE)


def gas_small(s):
    """A small gas station: a kiosk, and two pumps under a roof."""
    s.flat(-2.4, 6.9, -6.9, 6.9, ASPHALT, 0.04)
    w = block(s, -6.6, -2.6, -4.6, 4.6, 0, 3.4, WALL)
    F = w["F"]
    F.ribbon(0.6, 1.9, 0.5, 6.2, GLASS, SLATE, posts=2)
    F.door(6.9, 1.3, 2.3, GLASS)
    flat_roof(s, -6.6, -2.6, -4.6, 4.6, 3.4, rim=RED, over=0.2, h=0.7, w=0.4)
    ac(s, -4.8, 2.0, 3.4)
    s.box(-2.5, -1.9, 0, 1.1, -3.9, -2.3, SKY, top=WALL)
    canopy(s, -0.9, 5.6, -5.4, 5.4, 4.5, posts=((2.35, -3.6), (2.35, 3.6)))
    s.box(1.75, 2.95, 0, 0.18, -4.2, 4.2, CONCRETE)
    pump(s, 2.35, -1.5)
    pump(s, 2.35, 1.5)
    car(s, 4.3, -1.5, CAR_COLORS[1], False)
    pylon(s, 6.2, 6.2, 6.5, RED, LINE, w=1.3, board=2.6)


def gas_station(s):
    """A gas station with a shop: four pumps under a wide roof, and parking by the door."""
    s.flat(-6.4, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    w = block(s, -13.8, -6.4, -9.5, 9.5, 0, 4.2, WALL)
    F = w["F"]
    F.ribbon(0.6, 2.3, 0.6, 8.0, GLASS, SLATE, posts=3)
    F.ribbon(0.6, 2.3, 11.0, 18.4, GLASS, SLATE, posts=3)
    F.door(8.6, 1.8, 2.5, GLASS)
    F.slab(8.0, 11.0, 2.85, 3.05, 1.6, RED)
    F.sign(3.0, 16.0, 3.2, 4.0, RED, LINE)
    w["L"].ribbon(0.9, 1.6, 1.0, 6.4, GLASS)
    w["B"].door(3.0, 1.2, 2.2, DARK)
    flat_roof(s, -13.8, -6.4, -9.5, 9.5, 4.2, rim=RED, over=0.2, h=0.7, w=0.4)
    ac(s, -11.0, -5.0, 4.2, 2.0, 1.4, 1.0)
    ac(s, -11.0, 4.0, 4.2)
    vent(s, -8.5, 7.0, 4.2)
    s.box(-6.3, -5.5, 0, 1.9, 3.2, 5.6, SKY, top=WALL)
    s.box(-6.3, -5.6, 0, 1.0, -6.0, -4.2, AMBER, top=DARK)
    parking(s, -5.2, -0.4, -9.0, 9.0, 6, cars=(1, 4), asphalt=False)
    canopy(s, 1.2, 12.2, -10.5, 10.5, 5.2, posts=((4.0, -7.0), (4.0, 7.0), (9.4, -7.0), (9.4, 7.0)), thick=0.7)
    for x in (4.0, 9.4):
        s.box(x - 0.6, x + 0.6, 0, 0.18, -7.8, 7.8, CONCRETE)
        pump(s, x, -3.3)
        pump(s, x, 3.3)
        s.box(x - 0.25, x + 0.25, 0.18, 1.0, -0.3, 0.3, SLATE)
    car(s, 6.7, -3.3, CAR_COLORS[2], False)
    car(s, 11.3, 3.3, CAR_COLORS[0], False)
    pylon(s, 13.2, -13.2, 8.5, RED, LINE, w=1.6, board=3.4)
    planter(s, 12.9, 13.9, 6.0, 13.6)
    planter(s, -13.6, -6.8, 10.4, 11.4)


def diner(s):
    """A roadside diner: a long window, bright stripes and a big sign on the roof."""
    w = block(s, -5.6, 4.0, -6.6, 6.6, 0, 3.7, WALL_LOW, base=SLATE, base_h=0.5)
    for key in "FBLR":
        wall = w[key]
        wall.rect(0, wall.length, 0.55, 0.85, RED, 0.04)
        wall.rect(0, wall.length, 3.0, 3.25, RED, 0.04)
    F = w["F"]
    F.ribbon(1.15, 1.6, 0.5, 5.6, GLASS, SLATE, posts=3)
    F.ribbon(1.15, 1.6, 7.6, 12.7, GLASS, SLATE, posts=3)
    F.slab(5.8, 7.4, 0, 3.0, 1.3, WALL, top=RED)
    F.rect(6.1, 7.1, 0, 2.3, GLASS, 1.35)
    s.box(5.3, 5.9, 0, 0.3, -1.0, 1.0, CONCRETE)
    w["L"].ribbon(1.15, 1.6, 0.6, 6.0, GLASS, SLATE, posts=3)
    w["R"].ribbon(1.15, 1.6, 3.6, 9.0, GLASS, SLATE, posts=3)
    w["B"].door(2.0, 1.1, 2.2, DARK)
    flat_roof(s, -5.6, 4.0, -6.6, 6.6, 3.7, rim=SLATE_PALE, over=0.25, h=0.5, w=0.4)
    # The sign: a board standing along the front of the roof.
    s.box(2.9, 3.3, 4.2, 6.2, -4.2, 4.2, AMBER)
    s.box(2.85, 3.35, 4.9, 5.5, -3.6, 3.6, RED)
    for z in (-3.0, 3.0):
        s.box(2.95, 3.25, 3.7, 4.2, z - 0.15, z + 0.15, SLATE)
    ac(s, -2.5, -3.0, 3.7)
    vent(s, -3.5, 3.5, 3.7, 0.35, 1.2)
    vent(s, -1.5, 4.5, 3.7)
    planter(s, 4.2, 5.0, -6.0, -1.6)
    planter(s, 4.2, 5.0, 1.6, 6.0)


def cafe(s):
    """A cafe with a flat above it, a striped shade and tables under umbrellas out front."""
    h = 7.3
    w = block(s, -6.4, 1.8, -5.2, 5.2, 0, h, CREAM, base=BRICK, base_h=0.5)
    F = w["F"]
    F.rect(0.5, 6.6, 0.6, 2.7, SLATE, 0.05)
    F.rect(0.63, 6.47, 0.73, 2.57, GLASS, 0.1)
    F.rect(3.5, 3.64, 0.6, 2.7, SLATE, 0.14)
    F.door(7.6, 1.5, 2.4, GREEN_DARK)
    F.awning(0.3, 10.1, 3.3, 1.5, 0.55, (RED, WALL))
    F.sign(1.2, 9.2, 3.5, 4.3, GREEN_DARK, LINE)
    F.panes(4.9, 1.2, 1.6, 3, 0.4, 10.0)
    for key in "LR":
        w[key].panes(4.9, 1.2, 1.6, 2, 1.0, 7.2)
        w[key].pane(5.2, 0.9, 1.6, 1.6)
    w["B"].panes(4.9, 1.2, 1.6, 3, 0.4, 10.0)
    w["B"].door(1.2, 1.1, 2.2, DARK)
    F.slab(-0.05, 10.45, h - 0.3, h + 0.12, 0.3, BRICK)
    flat_roof(s, -6.4, 1.8, -5.2, 5.2, h, rim=BRICK, over=0.0, h=0.4, w=0.3)
    ac(s, -3.0, 2.0, h)
    s.box(-5.6, -4.8, h, h + 1.3, -4.4, -3.6, BRICK, top=DARK)
    # The terrace.
    s.flat(2.0, 6.9, -5.4, 5.4, CREAM, 0.05)
    for z, col in ((-3.4, RED), (0.0, AMBER), (3.4, GREEN)):
        s.cyl(4.4, z, 0.5, 0.7, 0.78, WALL, n=8)
        s.cyl(4.4, z, 0.06, 0, 2.2, SLATE, n=5)
        s.cyl(4.4, z, 1.35, 2.15, 2.75, col, n=8, r1=0)
        for dx, dz in ((0.8, 0), (-0.8, 0), (0, 0.8), (0, -0.8)):
            s.box(4.4 + dx - 0.2, 4.4 + dx + 0.2, 0, 0.45, z + dz - 0.2, z + dz + 0.2, WOOD)
    planter(s, 5.9, 6.6, -5.4, -1.2)
    planter(s, 5.9, 6.6, 1.2, 5.4)


def burger_bar(s):
    """A drive-in burger bar: a lane round the side to its window, a tall sign, and a giant cup on the roof."""
    s.flat(-6.9, 6.9, -6.9, -4.2, ASPHALT, 0.04)
    for x in (-4.0, 0.0, 4.0):
        s.flat(x - 0.8, x + 0.8, -5.62, -5.48, LINE, 0.09)
    w = block(s, -5.6, 1.6, -3.9, 3.6, 0, 3.8, WALL)
    F = w["F"]
    F.ribbon(0.7, 2.0, 0.5, 4.6, GLASS, SLATE, posts=2)
    F.door(5.3, 1.4, 2.4, GLASS)
    F.slab(4.8, 7.2, 2.75, 2.95, 1.3, AMBER)
    w["R"].pane(2.6, 1.1, 1.5, 1.2)
    w["R"].slab(2.0, 4.7, 2.6, 2.8, 1.5, AMBER)
    w["L"].ribbon(0.9, 1.7, 0.8, 4.5, GLASS)
    w["B"].door(1.2, 1.1, 2.2, DARK)
    flat_roof(s, -5.6, 1.6, -3.9, 3.6, 3.8, rim=RED, over=0.3, h=0.8, w=0.5)
    # The cup.
    s.cyl(-2.0, 0, 0.75, 3.8, 5.9, WALL, n=10, r1=1.05, top=WALL_LOW)
    s.cyl(-2.0, 0, 0.93, 4.55, 5.15, RED, n=10, r1=1.0)
    s.cyl(-1.7, 0.2, 0.09, 5.9, 6.9, RED, n=5)
    vent(s, -4.5, -2.5, 3.8, 0.3, 1.0)
    ac(s, -4.3, 2.0, 3.8)
    # The menu by the lane, and the sign by the road.
    s.box(-6.7, -6.5, 0.4, 2.3, -4.0, -2.6, DARK)
    s.box(-6.48, -6.44, 0.6, 2.1, -3.85, -2.75, AMBER)
    parking(s, 1.9, 6.9, -2.0, 5.6, 3, cars=(1,))
    pylon(s, 6.2, 6.3, 9.0, AMBER, RED, w=1.2, board=3.0)


def corner_store(s):
    """A corner shop: windows round two sides, green shades, and crates of fruit out front."""
    h = 4.3
    w = block(s, -6.3, 3.4, -5.6, 5.6, 0, h, WALL)
    F, L = w["F"], w["L"]
    F.rect(0.5, 7.6, 0.6, 2.6, SLATE, 0.05)
    F.rect(0.63, 7.47, 0.73, 2.47, GLASS, 0.1)
    for a in (2.9, 5.2):
        F.rect(a - 0.07, a + 0.07, 0.6, 2.6, SLATE, 0.14)
    F.door(8.8, 1.5, 2.4, DARK)
    F.awning(0.2, 11.0, 3.2, 1.4, 0.5, (GREEN, WALL))
    F.sign(1.2, 10.0, 3.35, 4.1, SKY, LINE)
    L.rect(0.5, 6.0, 0.6, 2.6, SLATE, 0.05)
    L.rect(0.63, 5.87, 0.73, 2.47, GLASS, 0.1)
    L.awning(0.3, 6.2, 3.2, 1.2, 0.5, (GREEN, WALL))
    w["R"].panes(1.4, 1.2, 1.2, 2, 2.0, 9.0)
    w["B"].door(2.0, 1.1, 2.2, DARK)
    flat_roof(s, -6.3, 3.4, -5.6, 5.6, h)
    ac(s, -3.5, -3.0, h)
    ac(s, -3.5, 2.0, h)
    vent(s, 0.5, 4.0, h)
    for i, col in enumerate((ORANGE, GREEN, RED, AMBER)):
        z = -5.2 + 1.5 * i
        s.box(3.6, 4.7, 0, 0.7, z, z + 1.2, WOOD, top=col)
    s.box(3.6, 4.5, 0, 1.9, 1.6, 3.0, SKY, top=WALL)


def family_restaurant(s):
    """A restaurant under a tiled roof, with its own parking lot and a sign by the road."""
    s.flat(0.6, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    w = block(s, -13.2, -1.2, -8.5, 8.5, 0, 4.0, CREAM, base=BRICK, base_h=0.6)
    F = w["F"]
    F.ribbon(1.0, 1.9, 0.8, 6.2, GLASS, SLATE, posts=3)
    F.ribbon(1.0, 1.9, 10.8, 16.2, GLASS, SLATE, posts=3)
    F.door(7.6, 1.8, 2.5, DARK)
    for key in "LR":
        w[key].ribbon(1.0, 1.9, 1.0, 11.0, GLASS, SLATE, posts=5)
    w["B"].door(3.0, 1.2, 2.2, DARK)
    w["B"].panes(1.6, 1.2, 1.2, 3, 6.0, 16.0)
    hip(s, -13.2, -1.2, -8.5, 8.5, 4.0, 3.4, BRICK, over=0.7)
    # The porch over the door.
    gable(s, -1.2, 1.8, -2.4, 2.4, 3.3, 1.5, "x", BRICK, wall=CREAM, over=0.3, end=0.2)
    for z in (-2.1, 2.1):
        s.box(1.35, 1.7, 0, 3.3, z - 0.18, z + 0.18, WALL)
    s.flat(-1.2, 2.2, -2.4, 2.4, CONCRETE, 0.07)
    s.box(-10.5, -9.5, 4.0, 8.4, 3.0, 4.0, BRICK, top=DARK)
    planter(s, -0.9, 0.2, -8.3, -3.0)
    planter(s, -0.9, 0.2, 3.0, 8.3)
    parking(s, 2.6, 7.8, -13.8, 13.8, 11, cars=(0, 2, 3, 6, 9), asphalt=False)
    s.box(-13.9, -13.3, 0, 1.5, -12.5, -10.3, GREEN_DARK, top=DARK)
    tree(s, 12.6, 12.4, 5.0)
    tree(s, -8.0, 12.0, 5.5, GREEN_DARK)
    pylon(s, 12.8, -13.2, 7.5, BRICK, CREAM, w=1.6, board=3.0)


def strip_mall(s):
    """A row of five small shops, each with its own colors, behind a parking lot."""
    h = 5.0
    s.flat(-3.8, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    s.flat(-5.2, -3.8, -14.2, 14.2, CONCRETE, 0.06)
    w = block(s, -14.0, -5.2, -14.2, 14.2, 0, h, WALL)
    looks = (((RED, WALL), RED), ((GREEN, WALL), GREEN_DARK), ((AMBER, WALL), ORANGE), ((SKY, WALL), SLATE_MID), ((BRICK, CREAM), BRICK))
    for i, (awning, sign) in enumerate(looks):
        shop_front(w["F"], 5.68 * i, 5.68 * (i + 1), h, awning, sign)
    w["L"].ribbon(1.0, 1.6, 1.0, 7.8, GLASS)
    for i in range(5):
        w["B"].door(5.68 * i + 2.2, 1.1, 2.2, DARK)
    flat_roof(s, -14.0, -5.2, -14.2, 14.2, h)
    for i in range(5):
        ac(s, -10.0, -11.4 + 5.68 * i, h)
    parking(s, -3.4, 1.8, -13.6, 13.6, 11, cars=(0, 1, 4, 7, 8), asphalt=False)
    parking(s, 8.8, 14.0, -13.6, 13.6, 11, cars=(2, 5, 10), asphalt=False)
    pylon(s, 14.0, 14.0, 7.0, WALL, RED, w=0.5, board=3.4)


def office(s, x0, x1, z0, z1, floors, wall=WALL, glass=GLASS, fh=3.8, rim=SLATE, units=2):
    """An office building: bands of glass round every floor."""
    h = 0.5 + floors * fh
    w = block(s, x0, x1, z0, z1, 0, h, wall)
    for key in "FBLR":
        wl = w[key]
        for f in range(floors):
            wl.ribbon(0.5 + f * fh + 0.9, 2.1, 0.6, wl.length - 0.6, glass, SLATE, posts=max(0, int(wl.length / 3.2) - 1))
    flat_roof(s, x0, x1, z0, z1, h, rim=rim)
    for i in range(units):
        ac(s, (x0 + x1) / 2, z0 + (z1 - z0) * (i + 0.5) / units, h, 2.2, 1.6, 1.1)
    return w, h


def office_block(s):
    """A three-floor office with a glass hall at the door, trees, and parking in front."""
    w, h = office(s, -12.0, 1.0, -13.5, 13.5, 3)
    s.box(1.0, 3.6, 0, h + 0.6, -3.2, 3.2, GLASS, top=SLATE)
    for z in (-3.2, -1.07, 1.07, 3.2):
        s.box(3.55, 3.75, 0, h + 0.6, z - 0.1, z + 0.1, SLATE)
    for y in (3.6, 7.4, 11.2):
        s.box(3.55, 3.7, y, y + 0.2, -3.2, 3.2, SLATE)
    s.box(3.6, 5.6, 2.9, 3.1, -2.4, 2.4, SLATE)
    s.box(3.62, 3.72, 0, 2.6, -1.0, 1.0, DARK)
    s.flat(1.0, 7.4, -13.5, 13.5, LAWN, 0.05)
    s.flat(3.6, 8.0, -1.6, 1.6, CONCRETE, 0.08)
    for z in (-10.5, -6.5, 6.5, 10.5):
        tree(s, 4.6, z, 5.2, GREEN if z < 0 else GREEN_DARK)
    s.flat(8.0, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    parking(s, 8.6, 13.8, -13.8, 13.8, 11, cars=(0, 1, 3, 4, 7, 9, 10), asphalt=False)
    s.box(6.6, 7.0, 0, 1.3, 2.4, 6.4, WALL_LOW, top=SKY)


def office_park(s):
    """Three low office buildings round a lawn with a pond, and parking along the front."""
    office(s, -21.0, -9.0, -21.0, 21.0, 4, units=4)
    office(s, -9.0, 11.0, -21.0, -10.0, 3, wall=WALL_LOW, rim=SLATE_MID, units=2)
    office(s, -9.0, 5.0, 11.0, 21.0, 2, wall=CREAM, glass=GLASS_PALE, rim=BRICK, units=2)
    # The link between the two larger buildings, all glass.
    s.box(-9.0, -5.5, 0, 8.0, -10.0, -6.0, GLASS, top=SLATE)
    s.flat(-9.0, 13.0, -10.0, 11.0, LAWN, 0.05)
    s.flat(-9.0, 13.0, -0.4, 1.4, CONCRETE, 0.08)
    s.flat(2.0, 3.8, -10.0, 11.0, CONCRETE, 0.08)
    s.box(-6.0, 0.5, 0, 0.2, 3.2, 9.0, CONCRETE, top=WATER)
    for x, z, c in ((6.5, -6.0, GREEN), (9.5, 5.5, GREEN_DARK), (-3.5, -4.5, GREEN_DARK), (6.0, 14.5, GREEN), (10.0, 18.5, GREEN_DARK), (-6.5, 1.8, GREEN)):
        tree(s, x, z, 6.0, c)
    for z in (-7.5, -3.5, 4.5, 8.5):
        bush(s, 12.0, z, 0.7, 0.9)
    s.flat(13.0, 21.8, -21.8, 21.8, ASPHALT, 0.04)
    parking(s, 15.8, 21.0, -21.0, 21.0, 17, cars=(0, 1, 2, 4, 5, 7, 8, 9, 12, 13, 15), asphalt=False)
    s.box(13.4, 13.9, 0, 1.6, -4.0, 4.0, WALL_LOW, top=SKY)


def headquarters(s):
    """A company's head office: a long block of six floors, a glass hall in the middle, and a square with a fountain."""
    w, h = office(s, -19.0, -5.0, -21.0, 21.0, 6, units=4)
    for key in "LR":
        w[key].rect(0, w[key].length, h - 1.2, h - 0.2, SKY, 0.06)
    w["F"].rect(0, 42.0, h - 1.2, h - 0.2, SKY, 0.06)
    w["B"].rect(0, 42.0, h - 1.2, h - 0.2, SKY, 0.06)
    hall = 15.5
    s.box(-5.0, 2.5, 0, hall, -7.5, 7.5, GLASS, top=SLATE)
    for z in (-7.5, -4.5, -1.5, 1.5, 4.5, 7.5):
        s.box(2.45, 2.65, 0, hall, z - 0.11, z + 0.11, SLATE)
    for y in (3.8, 7.6, 11.4, hall - 0.25):
        s.box(2.45, 2.6, y, y + 0.25, -7.5, 7.5, SLATE)
    for x in (-2.5, 0.0):
        s.box(x - 0.1, x + 0.1, 0, hall, -7.62, -7.5, SLATE)
        s.box(x - 0.1, x + 0.1, 0, hall, 7.5, 7.62, SLATE)
    s.box(2.5, 5.5, 3.3, 3.6, -3.5, 3.5, SLATE)
    s.box(2.6, 2.72, 0, 2.9, -1.5, 1.5, DARK)
    s.box(-13.5, -8.5, h, h + 3.2, -5.0, 5.0, SLATE_PALE, top=ROOF)
    # The square.
    s.flat(-5.0, 14.0, -21.0, 21.0, CONCRETE, 0.05)
    for z0, z1 in ((-20.0, -9.5), (9.5, 20.0)):
        s.flat(-3.5, 12.5, z0, z1, LAWN, 0.09)
    s.cyl(8.5, 0, 3.2, 0, 0.55, CONCRETE, n=14, top=WATER)
    s.cyl(8.5, 0, 0.5, 0.55, 1.5, CONCRETE, n=8, top=WATER)
    for x, z, c in ((0.0, -15.0, GREEN), (8.0, -12.5, GREEN_DARK), (4.0, -18.0, GREEN_DARK), (0.0, 15.0, GREEN_DARK), (8.0, 12.5, GREEN), (4.0, 18.0, GREEN)):
        tree(s, x, z, 6.5, c)
    for i, col in enumerate((RED, SKY, AMBER)):
        z = -5.5 - 1.6 * i
        s.box(12.9, 13.1, 0, 9.0, z - 0.1, z + 0.1, SLATE_PALE)
        s.box(12.95, 13.05, 7.4, 8.8, z + 0.1, z + 2.0, col)
    s.box(12.6, 13.2, 0, 1.8, 2.5, 8.5, WALL_LOW, top=SKY)
    s.flat(14.0, 21.8, -21.8, 21.8, ASPHALT, 0.04)
    parking(s, 16.0, 21.2, -21.2, 21.2, 17, cars=(0, 2, 3, 4, 6, 7, 10, 11, 12, 14, 16), asphalt=False)


def hotel(s):
    """A hotel of eight floors: a window to every room, a roof over the door for cars to pull in under, and its name on top."""
    floors, fh, pod = 8, 3.2, 4.4
    top = pod + floors * fh
    w = block(s, -12.5, -1.5, -13.0, 13.0, 0, top, CREAM, base=BRICK, base_h=0.6)
    F, B = w["F"], w["B"]
    F.ribbon(0.9, 2.8, 1.0, 10.4, GLASS, SLATE, posts=4)
    F.ribbon(0.9, 2.8, 15.6, 25.0, GLASS, SLATE, posts=4)
    F.door(11.6, 2.8, 3.0, DARK)
    F.rect(0, 26.0, pod - 0.5, pod, BRICK, 0.06)
    for f_ in range(floors):
        v = pod + f_ * fh
        F.panes(v + 0.8, 1.7, 1.6, 9, 0.6, 25.4, GLASS)
        B.panes(v + 0.8, 1.7, 1.6, 9, 0.6, 25.4, GLASS)
        for key in "LR":
            w[key].panes(v + 0.8, 1.4, 1.6, 3, 1.0, 10.0, GLASS_PALE)
    for a in (0.0, 25.4):
        F.slab(a, a + 0.6, 0, top + 0.9, 0.35, BRICK, top=ROOF)
    flat_roof(s, -12.5, -1.5, -13.0, 13.0, top, rim=BRICK)
    s.box(-9.5, -5.0, top, top + 2.8, -4.0, 4.0, SLATE_PALE, top=ROOF)
    ac(s, -7.0, -9.0, top, 2.2, 1.6, 1.1)
    ac(s, -7.0, 9.0, top, 2.2, 1.6, 1.1)
    # Its name, standing on the edge of the roof.
    s.box(-2.0, -1.6, top + 0.45, top + 2.6, -6.5, 6.5, RED)
    s.box(-1.62, -1.52, top + 1.1, top + 1.9, -5.6, 5.6, LINE)
    # The roof over the door, and the way under it.
    canopy(s, -1.5, 4.6, -5.0, 5.0, 4.0, WALL, BRICK, posts=((4.0, -4.4), (4.0, 4.4)), thick=0.5)
    s.flat(-1.5, 7.0, -13.0, 13.0, CONCRETE, 0.05)
    planter(s, -1.2, 0.0, -12.6, -6.2)
    planter(s, -1.2, 0.0, 6.2, 12.6)
    s.flat(7.0, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    parking(s, 8.6, 13.8, -13.8, 13.8, 11, cars=(0, 1, 2, 4, 6, 7, 9, 10), asphalt=False)
    tree(s, 5.6, -11.4, 5.5, GREEN_DARK)
    tree(s, 5.6, 11.4, 5.5, GREEN)


def supermarket(s):
    """A supermarket: one big low hall with its name across the front, a row of trolleys, and a parking lot as large again."""
    h = 7.2
    s.flat(-3.0, 21.8, -21.8, 21.8, ASPHALT, 0.04)
    w = block(s, -21.5, -4.5, -21.0, 21.0, 0, h, WALL)
    F = w["F"]
    F.rect(0, 42.0, h - 2.6, h - 0.3, RED, 0.06)
    F.sign(12.0, 30.0, h - 2.3, h - 0.6, WALL, RED, out=0.3)
    F.ribbon(0.8, 2.9, 14.5, 27.5, GLASS, SLATE, posts=5)
    F.door(19.2, 3.6, 3.1, DARK)
    F.ribbon(1.2, 1.8, 2.0, 11.0, GLASS_PALE, SLATE, posts=3)
    F.ribbon(1.2, 1.8, 31.0, 40.0, GLASS_PALE, SLATE, posts=3)
    # The porch over the doors.
    canopy(s, -4.5, -0.6, -7.5, 7.5, 3.9, WALL, RED, posts=((-1.0, -7.0), (-1.0, 0.0), (-1.0, 7.0)), thick=0.5)
    s.flat(-4.5, -3.0, -21.0, 21.0, CONCRETE, 0.06)
    w["L"].ribbon(1.2, 1.8, 2.0, 15.0, GLASS_PALE, SLATE, posts=4)
    for a in (4.0, 9.5, 15.0):
        rollup_door = w["B"]
        rollup_door.rect(a, a + 3.4, 0.9, 4.3, SLATE, 0.05)
        rollup_door.rect(a + 0.15, a + 3.25, 1.05, 4.15, SLATE_PALE, 0.1)
    w["B"].door(30.0, 1.2, 2.2, DARK)
    flat_roof(s, -21.5, -4.5, -21.0, 21.0, h)
    for z in (-15.0, -5.0, 5.0, 15.0):
        ac(s, -13.0, z, h, 2.6, 1.8, 1.2)
    s.box(-19.0, -15.5, h, h + 1.6, -3.0, 3.0, SLATE_PALE, top=ROOF)
    # Trolleys under a little roof, in the middle of the lot.
    for z in (-10.5, 10.5):
        s.box(5.8, 9.6, 2.0, 2.2, z - 1.3, z + 1.3, SKY, bottom=True)
        for x in (5.9, 9.5):
            s.box(x - 0.08, x + 0.08, 0, 2.0, z - 1.25, z - 1.1, SLATE_PALE)
            s.box(x - 0.08, x + 0.08, 0, 2.0, z + 1.1, z + 1.25, SLATE_PALE)
        s.box(6.3, 9.1, 0.25, 1.0, z - 0.7, z + 0.7, SLATE_PALE)
    parking(s, -1.6, 3.6, -21.0, 21.0, 17, cars=(0, 1, 3, 4, 5, 8, 9, 11, 12, 15, 16), asphalt=False)
    parking(s, 10.4, 15.6, -21.0, 21.0, 17, cars=(1, 2, 6, 7, 10, 13, 14), asphalt=False)
    parking(s, 15.6, 20.8, -21.0, 21.0, 17, cars=(0, 4, 9, 16), asphalt=False)
    pylon(s, 21.0, -20.6, 9.0, RED, LINE, w=1.6, board=3.6)
    tree(s, 20.4, 20.4, 5.5, GREEN_DARK)


def retail_park(s):
    """Shops round two sides of a parking lot: a long row across the back and a larger store down one side."""
    h = 5.4
    s.flat(-8.0, 21.8, -21.8, 9.0, ASPHALT, 0.04)
    # The row across the back.
    w = block(s, -21.5, -11.0, -21.0, 9.0, 0, h, WALL)
    looks = (((AMBER, WALL), ORANGE), ((SKY, WALL), SLATE_MID), ((RED, WALL), RED), ((GREEN, WALL), GREEN_DARK), ((BRICK, CREAM), BRICK))
    for i, (awning, sign) in enumerate(looks):
        shop_front(w["F"], 6.0 * i, 6.0 * (i + 1), h, awning, sign)
    for i in range(5):
        w["B"].door(6.0 * i + 2.4, 1.1, 2.2, DARK)
    flat_roof(s, -21.5, -11.0, -21.0, 9.0, h)
    for i in range(5):
        ac(s, -16.5, -18.0 + 6.0 * i, h)
    s.flat(-11.0, -8.0, -21.0, 9.0, CONCRETE, 0.06)
    # The larger store down the side, its front to the lot.
    h2 = 7.0
    v = block(s, -21.5, 14.0, 9.0, 21.0, 0, h2, CREAM, base=BRICK, base_h=0.6)
    R = v["R"]
    R.rect(10.5, 35.5, h2 - 2.4, h2 - 0.3, GREEN_DARK, 0.06)
    R.sign(16.0, 30.0, h2 - 2.1, h2 - 0.6, WALL, GREEN, out=0.3)
    R.ribbon(0.8, 2.8, 14.0, 32.0, GLASS, SLATE, posts=7)
    R.door(21.5, 3.0, 3.0, DARK)
    R.awning(13.0, 33.0, 4.3, 1.6, 0.5, (GREEN, WALL))
    v["F"].ribbon(1.0, 2.2, 1.5, 10.5, GLASS, SLATE, posts=3)
    v["L"].door(6.0, 3.4, 3.4, SLATE_PALE)
    v["L"].door(14.0, 3.4, 3.4, SLATE_PALE)
    flat_roof(s, -21.5, 14.0, 9.0, 21.0, h2, rim=BRICK)
    for x in (-14.0, -3.0, 8.0):
        ac(s, x, 15.0, h2, 2.4, 1.8, 1.2)
    s.flat(-8.0, 14.0, 6.6, 9.0, CONCRETE, 0.06)
    parking(s, -6.4, -1.2, -20.6, 5.6, 10, cars=(0, 2, 3, 6, 7, 9), asphalt=False)
    parking(s, 5.2, 10.4, -20.6, 5.6, 10, cars=(1, 4, 5, 8), asphalt=False)
    parking(s, 10.4, 15.6, -20.6, 5.6, 10, cars=(0, 3, 7), asphalt=False)
    planter(s, 15.0, 21.0, 9.6, 10.8)
    tree(s, 18.0, 15.5, 6.0, GREEN)
    tree(s, 20.4, -20.4, 5.5, GREEN_DARK)
    pylon(s, 20.8, 6.6, 8.5, WALL, AMBER, w=1.6, board=3.4)


# ---------------------------------------------------------------------------------- workshops and works

def rollup(wall, a, w, h, open=False, v=0.0, color=SLATE_PALE):
    """A big door that rolls up, shut or standing open."""
    wall.rect(a - 0.18, a + w + 0.18, v, v + h + 0.18, SLATE, 0.05)
    if open:
        wall.rect(a, a + w, v, v + h, DARK, 0.1)
        wall.rect(a, a + w, v + h - 0.5, v + h, color, 0.14)
    else:
        wall.rect(a, a + w, v, v + h, color, 0.1)
        n = max(2, int(h / 0.8))
        for i in range(1, n):
            wall.rect(a, a + w, v + h * i / n - 0.04, v + h * i / n + 0.04, SLATE, 0.14)


def works_walls(s, x0, x1, z0, z1, h, wall=WALL, band=DARK, band_h=1.0):
    """The walls of a works, as the kits draw them: pale, with a dark band round the top."""
    w = block(s, x0, x1, z0, z1, 0, h, wall)
    for key in "FBLR":
        w[key].rect(0, w[key].length, h - band_h, h, band, 0.04)
    return w


def trailer(s, x0, z, length=10.0, color=WALL, cab=None, stripe=None):
    """A truck's trailer backed up to a dock, with the truck still on it if a color is given for its cab."""
    s.box(x0, x0 + length, 1.15, 3.95, z - 1.28, z + 1.28, color, bottom=True)
    if stripe:
        s.box(x0 + 0.3, x0 + length - 0.3, 2.2, 2.9, z - 1.31, z + 1.31, stripe)
    s.box(x0 + 0.8, x0 + 3.2, 0, 1.15, z - 1.25, z + 1.25, DARK)
    if cab:
        x = x0 + length
        s.box(x - 2.6, x + 0.2, 0, 1.15, z - 1.25, z + 1.25, DARK)
        s.box(x + 0.3, x + 2.7, 0.5, 3.0, z - 1.2, z + 1.2, cab)
        s.box(x + 2.0, x + 2.75, 1.7, 2.6, z - 1.05, z + 1.05, GLASS)
        s.box(x + 0.4, x + 2.6, 0, 0.9, z - 1.25, z + 1.25, DARK)
    else:
        for dz in (-0.9, 0.9):
            s.box(x0 + length - 2.6, x0 + length - 2.3, 0, 1.15, z + dz - 0.1, z + dz + 0.1, SLATE)


def drum(s, x, z, color, y=0.0):
    s.cyl(x, z, 0.3, y, y + 0.9, color, n=8, top=SLATE)


def crates(s, x, z, n=3, size=1.1):
    """A small pile of wooden crates."""
    spots = ((0, 0, 0), (size * 1.05, 0.1, 0), (0.3, 0.2, 1), (size * 0.5, size * 1.1, 0), (-size * 1.0, 0.3, 0))
    for dx, dz, up in spots[:n]:
        s.box(x + dx - size / 2, x + dx + size / 2, up * size, (up + 1) * size, z + dz - size / 2, z + dz + size / 2, WOOD, top=CREAM)


def skylights(s, x0, x1, z0, z1, y, nx, nz):
    """Rows of roof windows, as the kits' factories have."""
    for i in range(nx):
        for j in range(nz):
            x = x0 + (x1 - x0) * (i + 0.5) / nx
            z = z0 + (z1 - z0) * (j + 0.5) / nz
            s.box(x - 1.4, x + 1.4, y, y + 0.5, z - 1.0, z + 1.0, WALL_LOW, top=GLASS)


def auto_shop(s):
    """A car repair shop: two big doors, one open with a car coming out, tires stacked by the wall."""
    h = 5.0
    s.flat(1.6, 6.9, -6.9, 6.9, ASPHALT, 0.04)
    w = works_walls(s, -6.4, 1.6, -6.6, 6.6, h, band=AMBER, band_h=1.1)
    F = w["F"]
    F.rect(0.6, 12.6, h - 0.75, h - 0.35, DARK, 0.08)
    rollup(F, 0.7, 3.4, 3.3, open=True)
    rollup(F, 4.9, 3.4, 3.3)
    F.door(9.3, 1.1, 2.3, DARK)
    F.pane(10.9, 1.0, 1.7, 1.4)
    w["L"].panes(2.6, 1.6, 1.0, 3)
    w["R"].panes(2.6, 1.6, 1.0, 3)
    w["B"].door(2.0, 1.1, 2.2, DARK)
    flat_roof(s, -6.4, 1.6, -6.6, 6.6, h)
    ac(s, -3.0, 3.5, h)
    vent(s, -4.5, -3.0, h, 0.3, 1.0)
    vent(s, -1.0, -4.5, h)
    car(s, 2.6, -4.2, CAR_COLORS[0], True)
    car(s, 4.6, 0.2, CAR_COLORS[4], True)
    for i in range(4):
        s.cyl(2.2, 5.9, 0.36, 0.26 * i, 0.26 * i + 0.24, DARK, n=9)
    for i in range(3):
        s.cyl(3.0, 6.1, 0.36, 0.26 * i, 0.26 * i + 0.24, DARK, n=9)
    drum(s, 2.0, 4.6, RED)
    drum(s, 2.7, 4.5, SKY)
    pylon(s, 6.3, -6.3, 5.5, AMBER, DARK, w=1.1, board=2.2)


def machine_shop(s):
    """A small metal workshop under a pitched roof: a wide door, a lean-to, gas bottles and a stove pipe."""
    eaves = 4.3
    s.flat(2.6, 6.9, -6.9, 6.9, CONCRETE, 0.04)
    w = block(s, -6.4, 2.6, -5.0, 3.6, 0, eaves, SLATE_PALE, base=DARK)
    F = w["F"]
    rollup(F, 2.2, 4.2, 3.5, color=AMBER)
    F.door(0.5, 1.1, 2.2, DARK)
    F.pane(7.1, 1.5, 1.1, 1.3)
    w["R"].panes(2.2, 1.6, 1.1, 3)
    w["B"].panes(2.2, 1.6, 1.1, 2)
    gable(s, -6.4, 2.6, -5.0, 3.6, eaves, 2.3, "x", SLATE, wall=SLATE_PALE, over=0.3, end=0.35)
    s.box(-3.0, -1.0, eaves + 2.2, eaves + 2.75, -1.3, -0.1, SLATE_MID, top=DARK)
    # The lean-to along one side.
    s.prism([(3.6, 0), (6.2, 0), (6.2, 2.5), (3.6, 3.3)], -5.6, 1.4, "x", WALL_LOW, colors=[None, WALL_LOW, SLATE, None])
    lean = Wall(s, (1.4, 0, 3.6), (0, 0, 1), (1, 0, 0), 2.6, 2.5)
    lean.door(0.7, 1.1, 2.1, DARK)
    s.cyl(-4.6, -3.4, 0.22, eaves, eaves + 3.6, SLATE_MID, n=7, top=DARK)
    s.cyl(-4.6, -3.4, 0.36, eaves + 3.6, eaves + 3.85, DARK, n=7)
    for i, col in enumerate((RED, SKY, GREEN_DARK)):
        s.cyl(3.0, -4.6 + 0.55 * i, 0.2, 0, 1.4, col, n=7, top=SLATE)
    crates(s, 4.8, 4.8, 3, 1.0)
    s.box(3.4, 5.6, 0, 1.2, -6.6, -5.4, GREEN_DARK, top=DARK)
    # A flat cart with steel on it.
    s.box(3.6, 6.4, 0.5, 0.65, -2.6, -1.2, SLATE)
    for i in range(3):
        s.tube((3.7, 0.78, -2.4 + 0.45 * i), (6.6, 0.78, -2.4 + 0.45 * i), 0.13, SLATE_MID, n=6)


def small_works(s):
    """A small works under a saw-tooth roof, with crates and a fork-lift in its yard."""
    h = 4.6
    s.flat(1.4, 6.9, -6.9, 6.9, CONCRETE, 0.04)
    w = works_walls(s, -6.6, 1.4, -6.4, 6.4, h, band=SLATE, band_h=0.8)
    F = w["F"]
    rollup(F, 0.8, 3.6, 3.3, open=True)
    F.panes(1.5, 1.6, 1.5, 3, 5.2, 11.2)
    F.door(11.4, 1.0, 2.2, DARK)
    w["L"].panes(1.6, 1.6, 1.4, 3)
    w["R"].panes(1.6, 1.6, 1.4, 3)
    w["B"].panes(1.6, 1.6, 1.4, 4)
    sawtooth(s, -6.6, 1.4, -6.4, 6.4, h, 3, 1.9, roof=SLATE)
    s.cyl(-5.4, 5.0, 0.35, h, h + 4.2, WALL_LOW, n=8, top=DARK)
    s.cyl(-5.4, 5.0, 0.42, h + 3.2, h + 3.6, AMBER, n=8)
    crates(s, 4.6, 3.6, 5, 1.1)
    crates(s, 5.4, -5.2, 2, 1.0)
    # The fork-lift.
    s.box(2.4, 4.1, 0.2, 1.1, -3.0, -1.9, AMBER)
    s.box(2.5, 3.5, 1.1, 2.1, -2.95, -1.95, DARK, top=AMBER)
    s.box(4.1, 4.25, 0, 2.6, -2.9, -2.0, DARK)
    s.box(4.25, 5.3, 0.25, 0.33, -2.85, -2.6, SLATE)
    s.box(4.25, 5.3, 0.25, 0.33, -2.3, -2.05, SLATE)
    s.box(4.4, 5.3, 0.33, 1.2, -2.95, -1.95, WOOD, top=CREAM)
    drum(s, 1.9, -5.8, SKY)
    drum(s, 2.6, -5.9, SKY)


def warehouse(s):
    """A warehouse: a row of loading docks with trucks at two of them, and an office at one end."""
    h = 8.6
    s.flat(-1.0, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    w = works_walls(s, -13.8, -1.0, -13.6, 13.6, h, band=SKY, band_h=1.2)
    F = w["F"]
    F.slab(0, 20.6, 0, 1.15, 0.9, CONCRETE)
    for i in range(5):
        a = 1.0 + 4.0 * i
        rollup(F, a, 2.8, 3.0, open=(i == 3), v=1.15)
        F.slab(a - 0.3, a + 3.1, 4.5, 4.65, 1.2, SLATE)
    # The office end.
    F.door(22.0, 1.2, 2.3, DARK)
    F.slab(21.4, 23.8, 2.6, 2.75, 1.4, SKY)
    F.panes(1.0, 1.4, 1.4, 2, 23.4, 27.0)
    F.panes(4.4, 1.4, 1.4, 3, 21.2, 27.0)
    w["L"].panes(1.0, 1.5, 1.4, 3, 0.6, 8.0)
    w["L"].panes(4.4, 1.5, 1.4, 3, 0.6, 8.0)
    w["R"].door(1.5, 1.1, 2.2, DARK)
    rollup(w["B"], 11.0, 4.0, 4.2)
    flat_roof(s, -13.8, -1.0, -13.6, 13.6, h)
    skylights(s, -12.6, -2.2, -11.5, 6.5, h, 2, 4)
    ac(s, -4.5, 10.6, h, 2.2, 1.6, 1.1)
    ac(s, -10.0, 10.6, h, 2.2, 1.6, 1.1)
    trailer(s, -0.1, -11.2, 9.5, WALL, cab=RED, stripe=SKY)
    trailer(s, -0.1, -3.2, 9.5, WALL_LOW, stripe=AMBER)
    crates(s, 4.6, 3.4, 3, 1.2)
    parking(s, 8.6, 13.8, 6.0, 13.8, 3, cars=(0, 2), asphalt=False)


def big_tank(s, x, z, r, h, band=AMBER):
    s.cyl(x, z, r + 0.15, 0, 0.5, SLATE, n=16)
    s.cyl(x, z, r, 0.5, h, WALL_LOW, n=16)
    s.cyl(x, z, r + 0.05, h * 0.62, h * 0.74, band, n=16)
    s.cyl(x, z, r + 0.12, h, h + 0.3, SLATE, n=16)
    s.cyl(x, z, r, h + 0.3, h + 1.1, WALL, n=16, r1=r * 0.25, top=SLATE)
    # A ladder up the side.
    s.box(x + r, x + r + 0.2, 0, h + 0.9, z - 0.4, z + 0.4, SLATE_MID)


def tank_farm(s):
    """A fuel depot: three big tanks inside a low wall, pipes to a pump house, and a roof to fill trucks under."""
    s.flat(0.5, 14.4, -14.4, 14.4, ASPHALT, 0.04)
    s.flat(-14.0, -0.6, -14.0, 14.0, CONCRETE, 0.05)
    for x0, x1, z0, z1 in ((-14.2, -0.4, -14.2, -13.8), (-14.2, -0.4, 13.8, 14.2), (-14.2, -13.8, -13.8, 13.8), (-0.8, -0.4, -13.8, 13.8)):
        s.box(x0, x1, 0, 0.9, z0, z1, WALL_LOW)
    for z in (-9.2, 0.0, 9.2):
        big_tank(s, -7.6, z, 4.1, 9.5)
        s.tube((-3.5, 0.7, z), (1.4, 0.7, z), 0.25, SLATE_PALE, n=7)
        s.cyl(-2.4, z, 0.45, 0.55, 0.85, RED, n=8)
    s.tube((1.4, 0.7, -9.2), (1.4, 0.7, 9.6), 0.3, SLATE_PALE, n=7)
    # The pump house.
    w = block(s, 1.2, 6.6, 6.2, 13.2, 0, 3.4, WALL)
    w["F"].door(1.0, 1.1, 2.2, DARK)
    w["F"].pane(3.4, 1.0, 2.4, 1.3)
    w["R"].panes(1.0, 1.4, 1.3, 2)
    flat_roof(s, 1.2, 6.6, 6.2, 13.2, 3.4, rim=AMBER)
    vent(s, 3.0, 8.0, 3.4)
    # Where trucks fill up.
    canopy(s, 3.4, 12.4, -12.4, -2.8, 5.6, color=WALL, band=AMBER, posts=((4.6, -7.6), (11.2, -7.6)), thick=0.6)
    s.box(4.0, 11.8, 0, 0.2, -8.2, -7.0, CONCRETE)
    for x in (6.4, 9.4):
        s.box(x - 0.3, x + 0.3, 0.2, 2.6, -7.9, -7.3, SLATE_MID, top=AMBER)
    s.tube((1.4, 0.7, -7.6), (6.4, 0.7, -7.6), 0.25, SLATE_PALE, n=7)
    # A tank truck under it.
    s.box(4.6, 12.0, 0, 1.0, -5.9, -3.7, DARK)
    s.tube((4.5, 2.1, -4.8), (10.0, 2.1, -4.8), 1.15, WALL_LOW, n=10, caps=SLATE_PALE)
    s.box(10.3, 12.2, 0.5, 2.9, -5.95, -3.65, AMBER)
    s.box(11.6, 12.25, 1.7, 2.5, -5.8, -3.8, GLASS)
    for i in range(3):
        drum(s, 8.2 + 0.75 * i, 5.4, RED)
    s.box(8.0, 13.0, 0, 2.0, 12.6, 13.6, SLATE_PALE)
    s.tube((8.6, 2.6, 13.1), (12.4, 2.6, 13.1), 0.6, AMBER, n=9, caps=SLATE)


def car_factory(s):
    """A car factory: a great hall under saw-tooth roof lights, offices in front, a paint shop with two chimneys, a water tower, and new cars lined up outside."""
    h = 9.0
    s.flat(5.5, 21.8, -21.8, 21.8, ASPHALT, 0.04)
    w = works_walls(s, -21.2, 5.5, -21.2, 13.0, h, band=DARK, band_h=1.3)
    sawtooth(s, -21.2, 5.5, -21.2, 13.0, h, 6, 2.3, roof=SLATE)
    for i in range(4):
        w["R"].panes(3.0, 4.2, 2.0, 1, 1.5 + 6.4 * i, 7.0 + 6.4 * i)
        w["B"].panes(3.0, 4.2, 2.0, 1, 1.5 + 8.0 * i, 9.0 + 8.0 * i)
    rollup(w["F"], 2.0, 4.6, 4.6, open=True)
    rollup(w["F"], 28.0, 4.6, 4.6)
    # The offices.
    ow, oh = office(s, 5.5, 10.5, -11.0, 7.0, 2, wall=WALL, units=1)
    ow["F"].door(8.2, 1.8, 2.5, DARK)
    ow["F"].slab(7.4, 10.8, 2.8, 3.0, 1.6, AMBER)
    ow["F"].sign(4.0, 14.0, oh - 1.1, oh - 0.15, AMBER, DARK)
    # The paint shop.
    pw = works_walls(s, -21.2, -7.0, 13.0, 21.2, 7.0, band=AMBER, band_h=1.0)
    pw["L"].panes(2.2, 1.8, 1.4, 4)
    rollup(pw["F"], 2.0, 3.6, 3.8)
    flat_roof(s, -21.2, -7.0, 13.0, 21.2, 7.0)
    stack(s, -17.5, 17.2, 7.0, 16.0, 1.1)
    stack(s, -12.5, 17.2, 7.0, 13.0, 1.0)
    for x in (-4.5, -1.5, 1.5):
        s.tube((x, 1.4, 14.0), (x, 1.4, 19.5), 1.2, AMBER, n=10, caps=SLATE)
        for z in (15.0, 18.5):
            s.box(x - 1.0, x + 1.0, 0, 0.6, z - 0.25, z + 0.25, SLATE)
    # The water tower.
    for dx, dz in ((-1.5, -1.5), (1.5, -1.5), (-1.5, 1.5), (1.5, 1.5)):
        s.box(9.5 + dx - 0.15, 9.5 + dx + 0.15, 0, 11.0, 16.0 + dz - 0.15, 16.0 + dz + 0.15, SLATE)
    s.cyl(9.5, 16.0, 2.6, 11.0, 15.0, WALL_LOW, n=12)
    s.cyl(9.5, 16.0, 2.65, 12.6, 13.4, SKY, n=12)
    s.cyl(9.5, 16.0, 2.8, 15.0, 16.4, SLATE, n=12, r1=0)
    # New cars, in rows.
    k = 0
    for x in (13.8, 18.9):
        for j in range(12):
            z = -20.0 + 2.45 * j
            s.flat(x - 2.4, x + 2.4, z - 1.26, z - 1.19, LINE, 0.09)
            if (j * 5 + k) % 9 != 0:
                car(s, x, z, CAR_COLORS[(j * 3 + k) % len(CAR_COLORS)], True)
        k += 2
    s.box(16.0, 18.4, 0, 2.6, 13.0, 15.4, WALL, top=SLATE)
    Wall(s, (18.4, 0, 13.0), (0, 0, 1), (1, 0, 0), 2.4, 2.6).pane(0.4, 1.0, 1.6, 1.1)
    s.box(18.6, 21.4, 0.9, 1.05, 14.1, 14.3, RED)


def factory(s):
    """A heavy works: two long sheds, a boiler house with a tall chimney, silos fed by a conveyor, tanks and pipes."""
    s.flat(8.5, 21.8, -21.8, 21.8, ASPHALT, 0.04)
    eaves = 10.0
    w = block(s, -21.0, 8.5, -9.0, 7.0, 0, eaves, WALL)
    for key in "LR":
        w[key].rect(0, w[key].length, eaves - 1.2, eaves, DARK, 0.04)
        for i in range(5):
            w[key].pane(2.0 + 5.7 * i, 3.4, 3.6, 3.0)
    gable(s, -21.0, 8.5, -9.0, 7.0, eaves, 3.2, "x", SLATE_MID, wall=WALL, over=0.4, end=0.4)
    s.box(-17.0, 4.5, eaves + 3.1, eaves + 4.0, -1.9, -0.1, SLATE_PALE, top=SLATE)
    rollup(w["F"], 5.4, 5.2, 5.0, open=True)
    w["F"].sign(1.5, 14.5, 6.4, 7.8, AMBER, DARK)
    # The lower shed beside it.
    low = block(s, -21.0, 1.0, 7.0, 16.5, 0, 6.8, WALL_LOW)
    low["L"].panes(2.6, 3.0, 2.2, 5)
    rollup(low["F"], 2.8, 4.0, 4.2)
    gable(s, -21.0, 1.0, 7.0, 16.5, 6.8, 2.0, "x", SLATE, wall=WALL_LOW, over=0.3, end=0.3)
    # The boiler house and its chimney.
    bw = works_walls(s, -21.0, -9.0, -21.0, -11.5, 8.0, band=AMBER, band_h=1.0)
    bw["R"].panes(2.6, 1.8, 2.4, 4)
    bw["F"].door(1.2, 1.2, 2.3, DARK)
    flat_roof(s, -21.0, -9.0, -21.0, -11.5, 8.0)
    stack(s, -17.8, -16.2, 8.0, 24.0, 1.5)
    stack(s, -12.6, -16.2, 8.0, 9.0, 0.8, bands=1)
    s.tube((-12.6, 6.0, -11.5), (-12.6, 6.0, -9.0), 0.6, SLATE_PALE, n=8)
    # Silos, and the belt that carries up to the top of them.
    for x in (-3.5, 2.2, 7.9):
        s.cyl(x, -16.5, 2.6, 0, 13.0, WALL_LOW, n=12)
        s.cyl(x, -16.5, 2.65, 8.0, 9.2, AMBER, n=12)
        s.cyl(x, -16.5, 2.7, 13.0, 14.6, SLATE, n=12, r1=0.5, top=DARK)
    s.box(-4.5, 8.9, 14.4, 15.5, -17.3, -15.7, SLATE_PALE, top=SLATE)
    s.prism([(-15.7, 15.5), (-15.7, 14.2), (-9.0, 9.0), (-9.0, 10.3)], 1.4, 3.0, "x", SLATE_PALE, colors=[SLATE_PALE, SLATE_PALE, None, SLATE])
    for x in (13.0, 17.0):
        s.tube((x, 1.5, -19.0), (x, 1.5, -12.5), 1.3, AMBER, n=10, caps=SLATE)
        for z in (-17.8, -13.7):
            s.box(x - 1.1, x + 1.1, 0, 0.6, z - 0.25, z + 0.25, SLATE)
    # Pipes on a rack, from the tanks to the shed.
    for z in (-11.0, -10.4):
        s.tube((8.5, 4.2, z), (17.0, 4.2, z), 0.22, SLATE_PALE, n=6)
    for x in (10.5, 14.0, 16.9):
        s.box(x - 0.12, x + 0.12, 0, 4.0, -11.3, -10.1, SLATE)
    trailer(s, 9.2, 2.6, 9.5, WALL, cab=SKY, stripe=AMBER)
    crates(s, 11.0, 9.5, 5, 1.3)
    crates(s, 15.5, 11.5, 3, 1.3)
    s.box(3.0, 8.0, 0, 3.0, 9.0, 14.0, WALL, top=ROOF)
    Wall(s, (8.0, 0, 9.0), (0, 0, 1), (1, 0, 0), 5.0, 3.0).door(0.6, 1.1, 2.2, DARK)
    Wall(s, (8.0, 0, 9.0), (0, 0, 1), (1, 0, 0), 5.0, 3.0).pane(2.4, 1.0, 2.0, 1.2)
    parking(s, 15.5, 20.7, 14.0, 21.4, 3, cars=(0, 1), asphalt=False)


def distribution(s):
    """A distribution center: one enormous shed with a truck dock every few meters."""
    h = 11.0
    s.flat(4.0, 21.8, -21.8, 21.8, ASPHALT, 0.04)
    w = works_walls(s, -21.4, 4.0, -21.4, 21.4, h, band=SKY, band_h=1.6)
    F = w["F"]
    F.rect(0, 42.8, h - 3.0, h - 2.6, SKY, 0.04)
    F.slab(0, 34.2, 0, 1.15, 0.9, CONCRETE)
    for i in range(8):
        a = 1.2 + 4.1 * i
        rollup(F, a, 2.8, 3.0, open=(i in (2, 5)), v=1.15)
        F.slab(a - 0.3, a + 3.1, 4.5, 4.65, 1.2, SLATE)
        F.rect(a + 1.0, a + 1.8, 5.0, 5.8, AMBER, 0.06)
    # The offices: a glass corner.
    s.box(4.0, 7.0, 0, 7.6, 13.6, 21.4, GLASS, top=SLATE)
    for y in (3.6, 7.35):
        s.box(3.95, 7.08, y, y + 0.25, 13.55, 21.48, SLATE)
    for z in (13.6, 16.2, 18.8, 21.4):
        s.box(6.95, 7.1, 0, 7.6, z - 0.1, z + 0.1, SLATE)
    s.box(7.0, 7.1, 0, 2.6, 16.8, 18.2, DARK)
    s.box(7.0, 8.8, 2.9, 3.1, 16.2, 18.8, SKY)
    for key in "LR":
        rollup(w[key], 3.0, 4.4, 4.6)
        w[key].panes(6.0, 2.2, 1.2, 4, 9.0, 24.0)
    for i in range(3):
        rollup(w["B"], 5.0 + 13.0 * i, 4.4, 4.6)
    flat_roof(s, -21.4, 4.0, -21.4, 21.4, h)
    skylights(s, -19.5, 2.0, -19.5, 19.5, h, 3, 6)
    for z in (-16.0, 0.0, 16.0):
        ac(s, -8.7, z + 3.2, h, 2.6, 1.8, 1.2)
    looks = ((0, WALL, RED, SKY), (1, WALL_LOW, None, AMBER), (3, WALL, None, GREEN), (4, CREAM, SKY, BRICK), (6, WALL, None, SKY), (7, WALL_LOW, AMBER, RED))
    for i, color, cab, stripe in looks:
        trailer(s, 4.9, -21.4 + 1.2 + 4.1 * i + 1.4, 9.5, color, cab=cab, stripe=stripe)
    s.box(17.5, 19.9, 0, 2.6, 18.0, 20.4, WALL, top=SLATE)
    s.box(20.1, 21.6, 0.9, 1.05, 19.1, 19.3, RED)
    parking(s, 9.6, 14.8, 14.6, 21.6, 3, cars=(0, 2), asphalt=False)


MADE = [
    ("res/1/k", townhouses),
    ("res/1/l", cottage_row),
    ("res/2/e", terrace),
    ("res/2/f", apartments),
    ("res/2/g", court),
    ("res/1/m", walkup),
    ("res/1/n", point_block),
    ("res/2/h", midrise),
    ("res/2/i", twin_blocks),
    ("res/3/c", condo_tower),
    ("res/3/d", slab_tower),
    ("res/3/e", twin_towers),
    ("res/3/f", terraces),
    ("com/1/h", gas_small),
    ("com/1/i", diner),
    ("com/1/j", cafe),
    ("com/1/k", burger_bar),
    ("com/1/l", corner_store),
    ("com/2/d", gas_station),
    ("com/2/e", family_restaurant),
    ("com/2/f", strip_mall),
    ("com/2/g", office_block),
    ("com/3/g", office_park),
    ("com/3/h", headquarters),
    ("com/2/h", hotel),
    ("com/3/i", supermarket),
    ("com/3/j", retail_park),
    ("ind/1/g", auto_shop),
    ("ind/1/h", machine_shop),
    ("ind/1/i", small_works),
    ("ind/2/h", warehouse),
    ("ind/2/i", tank_farm),
    ("ind/3/g", car_factory),
    ("ind/3/h", factory),
    ("ind/3/i", distribution),
]


def build(Model, palette_index, only=None):
    """Every building here as a model for the art file."""
    models = []
    for name, make in MADE:
        if only and name not in only:
            continue
        zone, size = name.split("/")[0], int(name.split("/")[1])
        lot = size * SQUARE
        scale = 1.0 / (lot * FILL[zone][size - 1])
        s = Solid()
        make(s)
        reach = max(max(abs(p[0]), abs(p[2])) for pts, _, _ in s.faces for p in pts)
        assert reach <= lot / 2 - 0.6, "%s reaches %.1f m from the middle of a lot %.1f m across" % (name, reach, lot)
        assert min(p[1] for pts, _, _ in s.faces for p in pts) == 0, name + " does not stand on the ground"
        model = Model(name)
        for pts, normals, color in s.faces:
            index = palette_index(color)
            for i in range(1, len(pts) - 1):
                model.triangle([pts[0] * scale, pts[i] * scale, pts[i + 1] * scale], [normals[0], normals[i], normals[i + 1]], index, 255)
        models.append(model)
    return models
