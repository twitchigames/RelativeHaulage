#!/usr/bin/env python3
"""
Draw the decals that every player of the designer can use, as one sheet, and write down where each one lies on it.

Usage:  python3 MakeDecals.py          (needs numpy and Pillow)
Writes: ../Assets/Resources/Designer/decals.png       the sheet: white, with the shapes in the alpha channel
        ../Assets/Core/Designer/DecalTable.cs         what is in each cell, as C# for DecalSheet

Everything is drawn here from plain lines and polygons, so the sheet is free of any font and of any licence.

Layout of the sheet
  * GRID x GRID square cells, filled row by row from the top left: first the letters, then the marks
  * a shape lies inside the middle of its cell, INSIDE pixels high, with an empty border, so that a small copy of the
    sheet that is used from far away does not mix two cells
  * a mark that repeats (hazard stripes) is drawn on into the border at its left and right, so that copies join without a line
"""
import math, os
import numpy as np
from PIL import Image, ImageDraw

GRID = 9
CELL = 224                 # nine of them are just under 2048, the largest picture that the game keeps as it is
INSIDE = 168
SMOOTH = 4                 # drawn this much larger and then made smaller, for smooth edges

THICK = 0.17               # of the lines of a letter, as a share of its height
SLOPE = 0.17               # how much of a corner of a letter is cut off
BRIDGE = 0.06              # the gaps that hold a stencil together
USUAL_WIDTH = 0.64

here = os.path.dirname(os.path.abspath(__file__))
SHEET = os.path.join(here, "..", "Assets", "Resources", "Designer", "decals.png")
TABLE = os.path.join(here, "..", "Assets", "Core", "Designer", "DecalTable.cs")


class Pen:
    """Draws in one cell. Places run from 0 to width and from 0 (bottom) to 1 (top)."""

    def __init__(self, width=1.0, clipped=True):
        self.width, self.clipped = width, clipped
        self.image = Image.new("L", (CELL * SMOOTH, CELL * SMOOTH), 0)
        self.draw = ImageDraw.Draw(self.image)

    def _pixel(self, p):
        half, scale = CELL * SMOOTH / 2, INSIDE * SMOOTH
        return half + (p[0] - self.width / 2) * scale, half - (p[1] - 0.5) * scale

    def shape(self, points, ink=255):
        self.draw.polygon([self._pixel(p) for p in points], fill=ink)

    def box(self, x0, y0, x1, y1, ink=255):
        self.shape([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], ink)

    def disc(self, x, y, radius, ink=255):
        (px, py), r = self._pixel((x, y)), radius * INSIDE * SMOOTH
        self.draw.ellipse([px - r, py - r, px + r, py + r], fill=ink)

    def ring(self, x, y, radius, thick):
        self.disc(x, y, radius)
        self.disc(x, y, radius - thick, 0)

    def line(self, points, thick=THICK, closed=False):
        """A line with sharp corners. Its ends stick out by half its thickness, so that they reach the edge of the letter."""
        p = [np.array(q, float) for q in points]
        if not closed:
            p[0] = p[0] - unit(p[1] - p[0]) * thick / 2
            p[-1] = p[-1] + unit(p[-1] - p[-2]) * thick / 2
        n = len(p)
        left, right = [], []
        for i in range(n):
            into = unit(p[i] - p[i - 1]) if closed or i > 0 else unit(p[1] - p[0])
            out = unit(p[(i + 1) % n] - p[i]) if closed or i < n - 1 else into
            side = unit(into + out)
            side = np.array([-side[1], side[0]])
            reach = thick / 2 / max(0.3, side @ np.array([-into[1], into[0]]))
            left.append(p[i] + side * reach)
            right.append(p[i] - side * reach)
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            self.shape([left[i], left[j], right[j], right[i]])

    def pixels(self):
        full = np.asarray(self.image, float)
        if self.clipped:
            (x0, y1), (x1, y0) = self._pixel((0, 0)), self._pixel((self.width, 1))
            kept = np.zeros_like(full)
            area = (slice(round(y0), round(y1)), slice(round(x0), round(x1)))
            kept[area] = full[area]
            full = kept
        return full.reshape(CELL, SMOOTH, CELL, SMOOTH).mean(axis=(1, 3))


def unit(v):
    return v / np.hypot(*v)


# ---- Letters ----

def letter(width, lines, bridges=(), loops=()):
    pen = Pen(width)
    for points in lines: pen.line(points)
    for points in loops: pen.line(points, closed=True)
    for box in bridges: pen.box(*box, ink=0)
    return pen


def letters():
    W, T, C, G = USUAL_WIDTH, THICK / 2, SLOPE, BRIDGE / 2
    l, r, b, t, m, c = T, W - T, T, 1 - T, 0.5, W / 2     # left, right, bottom, top, middle, centre
    up, down = (c - G, 0.5, c + G, 1), (c - G, 0, c + G, 0.5)          # a gap in the top line and in the bottom line
    by_left = (2 * T, 0, 2 * T + 2 * G, 1)                             # a gap just right of the left line

    def beside_left(y): return (2 * T, y - T - 0.01, 2 * T + 2 * G, y + T + 0.01)
    round_ = [(l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, t - C), (r - C, t), (l + C, t), (l, t - C)]

    yield "A", letter(W, [[(l, b), (l, t - C), (l + C, t), (r - C, t), (r, t - C), (r, b)], [(l, 0.4), (r, 0.4)]], [beside_left(0.4)])
    yield "B", letter(W, [[(l + T, m), (r - C * .7, m)]], [beside_left(m)], [[(l, b), (l, t), (r - C, t), (r, t - C), (r, m + C * .7), (r - C * .7, m), (r, m - C * .7), (r, b + C), (r - C, b)]])
    yield "C", letter(W, [[(r, t - 0.24), (r, t - C), (r - C, t), (l + C, t), (l, t - C), (l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, b + 0.24)]], [(0, m - G, 2 * T, m + G)])
    yield "D", letter(W, [], [up, down], [[(l, b), (r - C, b), (r, b + C), (r, t - C), (r - C, t), (l, t)]])
    yield "E", letter(0.58, [[(0.58 - T, t), (l, t), (l, b), (0.58 - T, b)], [(l, m), (0.50 - T, m)]], [beside_left(m)])
    yield "F", letter(0.56, [[(0.56 - T, t), (l, t), (l, b)], [(l, m), (0.48 - T, m)]], [beside_left(m)])
    yield "G", letter(W, [[(r, t - 0.24), (r, t - C), (r - C, t), (l + C, t), (l, t - C), (l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, 0.46), (c + T, 0.46)]], [(0, m - G, 2 * T, m + G)])
    yield "H", letter(W, [[(l, b), (l, t)], [(r, b), (r, t)], [(l, m), (r, m)]], [beside_left(m)])
    yield "I", letter(2 * T, [[(T, b), (T, t)]], [(0, m - G, 2 * T, m + G)])
    yield "J", letter(0.58, [[(0.58 - T, t), (0.58 - T, b + C), (0.58 - T - C, b), (l + C, b), (l, b + C), (l, b + 0.24)]], [(0.29 - G, 0, 0.29 + G, 0.4)])
    yield "K", letter(W, [[(l, b), (l, t)], [(r, t + 0.02), (l + 0.14, m)], [(l + 0.14, m), (r, b - 0.02)]], [by_left])
    yield "L", letter(0.56, [[(l, t), (l, b), (0.56 - T, b)]], [(2 * T, 0, 2 * T + 2 * G, 0.4)])
    yield "M", letter(0.84, [[(l, b), (l, t), (0.42, 0.36), (0.84 - T, t), (0.84 - T, b)]], [(0.42 - G, 0.2, 0.42 + G, 0.6)])
    yield "N", letter(0.68, [[(l, b), (l, t)], [(l, t), (0.68 - T, b)], [(0.68 - T, b), (0.68 - T, t)]], [(2 * T, 0.5, 2 * T + 2 * G, 1), (0.68 - 2 * T - 2 * G, 0, 0.68 - 2 * T, 0.5)])
    yield "O", letter(W, [], [up, down], [round_])
    yield "P", letter(W, [[(l, b), (l, t), (r - C, t), (r, t - C), (r, 0.4 + C * .8), (r - C * .8, 0.4), (l, 0.4)]], [beside_left(0.4)])
    yield "Q", letter(W, [[(c + 0.02, 0.32), (r + 0.05, b - 0.05)]], [up], [round_])
    yield "R", letter(W, [[(l, b), (l, t), (r - C, t), (r, t - C), (r, 0.44 + C * .7), (r - C * .7, 0.44), (l, 0.44)], [(c + 0.07, 0.36), (r - 0.01, b)]], [beside_left(0.44)])
    yield "S", letter(W, [[(r, t - 0.19), (r, t - C), (r - C, t), (l + C, t), (l, t - C), (l, m + C * .8), (l + C * .8, m), (r - C * .8, m), (r, m - C * .8), (r, b + C), (r - C, b), (l + C, b), (l, b + C), (l, b + 0.19)]], [up, down])
    yield "T", letter(W, [[(l, t), (r, t)], [(c, t), (c, b)]], [(0, 1 - 2 * T - 2 * G, W, 1 - 2 * T)])
    yield "U", letter(W, [[(l, t), (l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, t)]], [down])
    yield "V", letter(0.70, [[(l - 0.02, t + 0.05), (0.35, b - 0.02)], [(0.72 - T, t + 0.05), (0.35, b - 0.02)]], [(0.35 - G, 0, 0.35 + G, 0.6)])
    yield "W", letter(0.92, [[(l, t), (l + 0.06, b), (0.46, 0.62), (0.86 - T, b), (0.92 - T, t)]], [(0.46 - G, 0.3, 0.46 + G, 0.8)])
    yield "X", letter(0.70, [[(l, b), (0.70 - T, t)], [(l, t), (0.70 - T, b)]], [(0, m - G, 0.70, m + G)])
    yield "Y", letter(0.70, [[(l, t + 0.03), (0.35, 0.46)], [(0.70 - T, t + 0.03), (0.35, 0.46)], [(0.35, 0.4), (0.35, b)]], [(0, 0.40 - G, 0.70, 0.40 + G)])
    yield "Z", letter(W, [[(l, t), (r, t), (l, b), (r, b)]], [(0, m - G, W, m + G)])

    yield "0", letter(W, [], [(0, m - G, W, m + G)], [round_])
    yield "1", letter(0.40, [[(l - 0.02, t - 0.14), (0.40 - T, t), (0.40 - T, b)]], [(0.2, m - G, 0.4, m + G)])
    yield "2", letter(W, [[(l, t - 0.19), (l, t - C), (l + C, t), (r - C, t), (r, t - C), (r, 0.56), (l, b), (r, b)]], [up, (c - G + 0.06, 0, c + G + 0.06, 2 * T)])
    yield "3", letter(W, [[(l, t - 0.19), (l, t - C), (l + C, t), (r - C, t), (r, t - C), (r, m + C * .7), (r - C * .7, m), (r, m - C * .7), (r, b + C), (r - C, b), (l + C, b), (l, b + C), (l, b + 0.19)], [(c, m), (r - C * .7, m)]], [])
    yield "4", letter(W, [[(r - 0.06, b), (r - 0.06, t), (l, 0.3), (r + 0.1, 0.3)]], [(r - 0.06 - T - 2 * G, 0.1, r - 0.06 - T, 0.5)])
    yield "5", letter(W, [[(r, t), (l, t), (l, 0.58), (r - C, 0.58), (r, 0.58 - C), (r, b + C), (r - C, b), (l + C, b), (l, b + C), (l, b + 0.19)]], [down, (2 * T, 0.8, 2 * T + 2 * G, 1)])
    yield "6", letter(W, [[(r, t - 0.19), (r, t - C), (r - C, t), (l + C, t), (l, t - C), (l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, 0.58 - C), (r - C, 0.58), (l, 0.58)]], [down])
    yield "7", letter(W, [[(l, t), (r, t), (c - 0.08, b - 0.03)]], [(0, m - G, W, m + G)])
    yield "8", letter(W, [[(l + C * .7, m), (r - C * .7, m)]], [up, down], [[(l + C * .7, m), (l, m - C * .7), (l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, m - C * .7), (r - C * .7, m), (r, m + C * .7), (r, t - C), (r - C, t), (l + C, t), (l, t - C), (l, m + C * .7)]])
    yield "9", letter(W, [[(l, b + 0.19), (l, b + C), (l + C, b), (r - C, b), (r, b + C), (r, t - C), (r - C, t), (l + C, t), (l, t - C), (l, 0.42 + C), (l + C, 0.42), (r, 0.42)]], [up])

    yield "-", letter(0.40, [[(T, m), (0.40 - T, m)]])
    yield ".", letter(2 * T, [[(T, T), (T, T + 0.001)]])
    yield "/", letter(0.50, [[(0.04, b), (0.46, t)]])
    yield "'", letter(2 * T, [[(T, t), (T, t - 0.10)]])
    yield "+", letter(0.52, [[(T, m), (0.52 - T, m)], [(0.26, m - 0.18), (0.26, m + 0.18)]])
    yield "!", letter(2 * T, [[(T, t), (T, 0.42)], [(T, T), (T, T + 0.001)]])


# ---- Marks ----

def around(x, y, radius, corners, start=90.0):
    return [(x + radius * math.cos(math.radians(start + 360.0 * i / corners)), y + radius * math.sin(math.radians(start + 360.0 * i / corners))) for i in range(corners)]


def mark(draw, clipped=True):
    pen = Pen(1.0, clipped)
    draw(pen)
    return pen


def hazard(pen):
    for i in range(-3, 6):
        x = i * 0.5
        pen.shape([(x, 0), (x + 0.25, 0), (x + 0.75, 1), (x + 0.5, 1)])
    pen.box(-1, -1, 2, 0, 0)
    pen.box(-1, 1, 2, 2, 0)


def dashes(pen):
    for i in (-1, 0, 1): pen.box(i + 0.15, 0, i + 0.85, 1)


def chevron(pen, foot, thick):
    pen.shape([(0, foot), (0.5, foot + 0.45), (1, foot), (1, foot + thick), (0.5, foot + thick + 0.45), (0, foot + thick)])


def warning(pen):
    pen.shape([(0.02, 0.07), (0.98, 0.07), (0.5, 0.93)])
    pen.shape([(0.46, 0.66), (0.54, 0.66), (0.525, 0.37), (0.475, 0.37)], 0)
    pen.disc(0.5, 0.26, 0.048, 0)


def docking_ring(pen):
    pen.ring(0.5, 0.5, 0.42, 0.07)
    pen.ring(0.5, 0.5, 0.20, 0.05)
    for x0, y0, x1, y1 in ((0.46, 0.76, 0.54, 1), (0.46, 0, 0.54, 0.24), (0, 0.46, 0.24, 0.54), (0.76, 0.46, 1, 0.54)): pen.box(x0, y0, x1, y1)


def docking_corners(pen):
    for x, y in ((0, 0), (1, 0), (0, 1), (1, 1)):
        for wide, high in ((0.32, 0.09), (0.09, 0.32)):
            pen.box(min(x, abs(x - wide)), min(y, abs(y - high)), max(x, abs(x - wide)), max(y, abs(y - high)))
    pen.line([(0.40, 0.5), (0.60, 0.5)], 0.06)
    pen.line([(0.5, 0.40), (0.5, 0.60)], 0.06)


def landing(pen):
    pen.ring(0.5, 0.5, 0.5, 0.08)
    for x in (0.30, 0.60): pen.box(x, 0.26, x + 0.10, 0.74)
    pen.box(0.36, 0.455, 0.64, 0.545)


def no_entry(pen):
    pen.disc(0.5, 0.5, 0.5)
    pen.box(0.18, 0.42, 0.82, 0.58, 0)


def hexagon_frame(pen):
    pen.shape(around(0.5, 0.5, 0.5, 6))
    pen.shape(around(0.5, 0.5, 0.38, 6), 0)


def two_lines(pen):
    pen.box(0, 0, 1, 0.36)
    pen.box(0, 0.64, 1, 1)


def line_and_thin_line(pen):
    pen.box(0, 0.34, 1, 1)
    pen.box(0, 0, 1, 0.14)


def square_frame(pen):
    pen.box(0, 0, 1, 1)
    pen.box(0.12, 0.12, 0.88, 0.88, 0)


def curve(*pieces):
    """The points along curves that go on into each other: a start, and then two handles and an end for each piece."""
    points, start = [], pieces[0]
    for i in range(1, len(pieces), 3):
        a, b, end = pieces[i:i + 3]
        for t in np.linspace(0, 1, 24, endpoint=False):
            points.append(tuple((1 - t) ** 3 * start[k] + 3 * (1 - t) ** 2 * t * a[k] + 3 * (1 - t) * t ** 2 * b[k] + t ** 3 * end[k] for k in (0, 1)))
        start = end
    return points + [start]


def arc(x, y, wide, high, start, end, tilt=0.0):
    """The points on a piece of an ellipse, with angles in degrees."""
    c, s = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
    places = [(wide * math.cos(math.radians(a)), high * math.sin(math.radians(a))) for a in np.linspace(start, end, 48)]
    return [(x + px * c - py * s, y + px * s + py * c) for px, py in places]


def band(pen, x, y, outer, inner, start, end, tilt=0.0, ink=255):
    """The area between two ellipses, given by half their width and height."""
    pen.shape(arc(x, y, *outer, start, end, tilt) + arc(x, y, *inner, start, end, tilt)[::-1], ink)


def checkers(pen):
    for i in (-1, 0, 1):
        pen.box(i, 0.5, i + 0.5, 1)
        pen.box(i + 0.5, 0, i + 1, 0.5)


def arrow_line(pen):
    for i in range(-2, 4):
        x = i * 0.5 + 0.02
        pen.shape([(x, 0), (x + 0.2, 0), (x + 0.46, 0.5), (x + 0.2, 1), (x, 1), (x + 0.26, 0.5)])


def radiation(pen):
    pen.disc(0.5, 0.5, 0.095)
    for middle in (30, 150, 270): band(pen, 0.5, 0.5, (0.5, 0.5), (0.155, 0.155), middle - 30, middle + 30)


def fire(pen):
    pen.shape(curve((0.50, 0), (0.22, 0), (0.08, 0.18), (0.14, 0.42), (0.16, 0.52), (0.22, 0.58), (0.24, 0.68), (0.30, 0.62), (0.33, 0.58), (0.34, 0.53), (0.42, 0.66), (0.42, 0.84), (0.36, 1.0),
                    (0.62, 0.92), (0.72, 0.74), (0.72, 0.58), (0.76, 0.62), (0.77, 0.66), (0.77, 0.70), (0.98, 0.40), (0.88, 0), (0.50, 0)))
    pen.shape(curve((0.51, 0.07), (0.36, 0.07), (0.30, 0.18), (0.35, 0.29), (0.39, 0.37), (0.48, 0.40), (0.49, 0.53), (0.62, 0.45), (0.70, 0.32), (0.67, 0.20), (0.65, 0.11), (0.59, 0.07), (0.51, 0.07)), 0)


def gear(pen):
    teeth = 8
    for i in range(teeth):
        a = math.radians(360 * i / teeth)
        out, side = np.array([math.cos(a), math.sin(a)]), np.array([-math.sin(a), math.cos(a)])
        pen.shape([tuple(0.5 + out * far + side * wide) for far, wide in ((0.3, -0.12), (0.5, -0.075), (0.5, 0.075), (0.3, 0.12))])
    pen.disc(0.5, 0.5, 0.37)
    pen.disc(0.5, 0.5, 0.17, 0)


def anchor(pen):
    pen.box(0.455, 0.06, 0.545, 0.80)
    pen.ring(0.5, 0.88, 0.12, 0.055)
    pen.box(0.27, 0.61, 0.73, 0.695)
    band(pen, 0.5, 0.43, (0.43, 0.43), (0.335, 0.335), 198, 342)
    for x in (-1, 1): pen.shape([(0.5 + x * 0.50, 0.22), (0.5 + x * 0.455, 0.47), (0.5 + x * 0.25, 0.32)])


def shield(pen):
    def outline(k): return [(0.5 + (x - 0.5) * k, 0.52 + (y - 0.52) * k) for x, y in curve((0.5, 0), (0.22, 0.14), (0.07, 0.36), (0.07, 0.86), (0.24, 0.86), (0.38, 0.90), (0.5, 1.0), (0.62, 0.90), (0.76, 0.86), (0.93, 0.86), (0.93, 0.36), (0.78, 0.14), (0.5, 0))]
    pen.shape(outline(1))
    pen.shape(outline(0.84), 0)
    pen.shape(outline(0.70))
    pen.shape([(0.28, 0.40), (0.5, 0.58), (0.72, 0.40), (0.72, 0.52), (0.5, 0.70), (0.28, 0.52)], 0)


def planet(pen):
    tilt, outer, inner = 22, (0.52, 0.165), (0.40, 0.095)
    band(pen, 0.5, 0.5, outer, inner, 0, 180, tilt)
    pen.disc(0.5, 0.5, 0.335, 0)
    pen.disc(0.5, 0.5, 0.295)
    band(pen, 0.5, 0.5, (0.56, 0.205), (0.36, 0.055), 180, 360, tilt, 0)
    band(pen, 0.5, 0.5, outer, inner, 180, 360, tilt)


def wings(pen):
    for side in (-1, 1):
        for i in range(3):   # the feathers, each shorter than the one above it
            y, tip = 0.60 - 0.155 * i, 0.5 - 0.095 * i
            pen.shape([(0.5 + side * x, at) for x, at in ((0.10, y - 0.06), (0.10, y + 0.06), (tip, y + 0.20), (tip - 0.05, y + 0.06))])
    pen.shape(around(0.5, 0.46, 0.30, 4), 0)
    pen.shape(around(0.5, 0.46, 0.245, 4))
    pen.shape(around(0.5, 0.46, 0.12, 4), 0)


# name, drawing, how many times as wide as high it starts, and whether it is repeated instead of stretched when it gets longer
def marks():
    yield "Line", mark(lambda p: p.box(0, 0, 1, 1)), 8, False
    yield "Two lines", mark(two_lines), 8, False
    yield "Thin line", mark(line_and_thin_line), 8, False
    yield "Hazard", mark(hazard, False), 6, True
    yield "Dashes", mark(dashes, False), 6, True
    yield "Arrow line", mark(arrow_line, False), 6, True
    yield "Checkers", mark(checkers, False), 6, True
    yield "Arrow", mark(lambda p: p.shape([(0.36, 0), (0.64, 0), (0.64, 0.5), (0.95, 0.5), (0.5, 1), (0.05, 0.5), (0.36, 0.5)])), 1, False
    yield "Chevron", mark(lambda p: chevron(p, 0.14, 0.27)), 1, False
    yield "Two chevrons", mark(lambda p: (chevron(p, 0, 0.2), chevron(p, 0.35, 0.2))), 1, False
    yield "Disc", mark(lambda p: p.disc(0.5, 0.5, 0.5)), 1, False
    yield "Ring", mark(lambda p: p.ring(0.5, 0.5, 0.5, 0.12)), 1, False
    yield "Target", mark(lambda p: (p.ring(0.5, 0.5, 0.5, 0.12), p.disc(0.5, 0.5, 0.2))), 1, False
    yield "Hexagon", mark(lambda p: p.shape(around(0.5, 0.5, 0.5, 6))), 1, False
    yield "Hexagon frame", mark(hexagon_frame), 1, False
    yield "Triangle", mark(lambda p: p.shape([(0.02, 0.07), (0.98, 0.07), (0.5, 0.93)])), 1, False
    yield "Diamond", mark(lambda p: p.shape(around(0.5, 0.5, 0.5, 4))), 1, False
    yield "Star", mark(lambda p: p.shape([q for pair in zip(around(0.5, 0.48, 0.52, 5), around(0.5, 0.48, 0.21, 5, 126)) for q in pair])), 1, False
    yield "Square frame", mark(square_frame), 1, False
    yield "Warning", mark(warning), 1, False
    yield "No entry", mark(no_entry), 1, False
    yield "Dock ring", mark(docking_ring), 1, False
    yield "Dock corners", mark(docking_corners), 1, False
    yield "Landing", mark(landing), 1, False
    yield "Radiation", mark(radiation), 1, False
    yield "Power", mark(lambda p: p.shape([(0.64, 1), (0.14, 0.43), (0.45, 0.43), (0.34, 0), (0.86, 0.59), (0.54, 0.59)])), 1, False
    yield "Fire", mark(fire), 1, False
    yield "Workshop", mark(gear), 1, False
    yield "Harbour", mark(anchor), 1, False
    yield "Shield", mark(shield), 1, False
    yield "Planet", mark(planet), 1, False
    yield "Wings", mark(wings), 1, False


def number(value):
    return repr(round(value, 4))


def main():
    signs, shapes = list(letters()), list(marks())
    cells = [pen for _, pen in signs] + [shape[1] for shape in shapes]
    assert len(cells) <= GRID * GRID, "the sheet is full"
    alpha = np.zeros((GRID * CELL, GRID * CELL))
    for i, pen in enumerate(cells):
        y, x = (i // GRID) * CELL, (i % GRID) * CELL
        alpha[y:y + CELL, x:x + CELL] = pen.pixels()
    sheet = np.full(alpha.shape + (4,), 255, np.uint8)
    sheet[..., 3] = np.round(alpha)
    Image.fromarray(sheet).save(SHEET, optimize=True)

    with open(TABLE, "w", newline="\n") as file:
        file.write("// Written by SourceData/MakeDecals.py together with the sheet decals.png. Change it there, not here.\n\n")
        file.write("namespace RelativisticTrader.Core\n{\n    internal static class DecalTable\n    {\n")
        file.write(f"        public const int Grid = {GRID};\n")
        file.write(f"        public const double InsideShare = {number(INSIDE / CELL)};   // how much of a cell the shape takes up\n\n")
        file.write("        /// <summary>Every sign for a text, in the order of the cells, with its width as a share of its height.</summary>\n")
        file.write("        public static readonly (char sign, double width)[] Signs =\n        {\n")
        for sign, pen in signs: file.write("            (" + ("'\\''" if sign == "'" else f"'{sign}'") + f", {number(pen.width)}),\n")
        file.write("        };\n\n")
        file.write("        /// <summary>The marks, in the cells after the signs: name, starting width as a share of the height, and whether a longer one repeats.</summary>\n")
        file.write("        public static readonly (string name, double wide, bool repeats)[] Marks =\n        {\n")
        for name, _, wide, repeats in shapes: file.write(f'            ("{name}", {number(float(wide))}, {str(repeats).lower()}),\n')
        file.write("        };\n    }\n}\n")
    print(f"{len(signs)} signs and {len(shapes)} marks -> {os.path.normpath(SHEET)} ({os.path.getsize(SHEET) // 1024} kB)")


main()
