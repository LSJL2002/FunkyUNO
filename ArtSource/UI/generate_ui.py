"""
FunkyUNO UI asset generator.

Builds every UI sprite as an SVG (ArtSource/UI/svg), renders it to PNG with headless
Chrome (Assets/Art/UI), and writes a Unity .meta next to each PNG so it imports as a
Sprite with its 9-slice borders already set. Re-run any time:

    python ArtSource/UI/generate_ui.py

Existing .meta files are left alone (so GUIDs and any tweaks you made in Unity survive).
Delete a .meta if you want it regenerated.
"""
import math
import os
import random
import shutil
import subprocess
import sys
import threading
import uuid
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from PIL import Image, ImageChops

sys.path.insert(0, str(Path(__file__).resolve().parent))

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
SVG_DIR = HERE / "svg"
PREVIEW_DIR = HERE / "previews"
PNG_DIR = ROOT / "Assets" / "3.Art" / "UI"
TMP_DIR = HERE / ".render_tmp"

CHROME_CANDIDATES = [
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
]

# Editable text baked into the title logo.
LOGO_WORD = "FUNKY"
LOGO_RIBBON = "CARDS"

# ---------------------------------------------------------------- palette
OUT = "#1C0E3A"  # the chunky outline / drop shadow colour
PAL = {  # light, base, dark
    "red": ("#FF8A97", "#FF4057", "#C81E3A"),
    "yellow": ("#FFE68A", "#FFC531", "#E08E00"),
    "green": ("#8AF2B4", "#2DD36F", "#139A4A"),
    "blue": ("#8CC2FF", "#2E8BFF", "#1A5AD1"),
    "purple": ("#C3A1FF", "#8A4DFF", "#5626C0"),
    "orange": ("#FFC08A", "#FF8A2A", "#D95E00"),
    "gray": ("#DAD6E3", "#AAA4BA", "#77718A"),
}
CREAM, CREAM_D = "#FFF4DE", "#EBCF9E"
DARK, DARK_LINE = "#2B1758", "#4B2C8C"
FONT = "'Segoe UI Black','Arial Black',sans-serif"
FONT_SEMI = "'Segoe UI Semibold','Segoe UI',sans-serif"

_ids = [0]


def uid(p="i"):
    _ids[0] += 1
    return f"{p}{_ids[0]}"


def f(v):
    return f"{v:.2f}".rstrip("0").rstrip(".")


def vgrad(gid, stops):
    s = "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in stops)
    return f'<linearGradient id="{gid}" x1="0" y1="0" x2="0" y2="1">{s}</linearGradient>'


def circ(cx, cy, r):
    return f"M{f(cx - r)} {f(cy)} a{f(r)} {f(r)} 0 1 0 {f(2 * r)} 0 a{f(r)} {f(r)} 0 1 0 {f(-2 * r)} 0 Z"


def rr(x, y, w, h, r):
    return (f"M{f(x + r)} {f(y)} H{f(x + w - r)} A{f(r)} {f(r)} 0 0 1 {f(x + w)} {f(y + r)} "
            f"V{f(y + h - r)} A{f(r)} {f(r)} 0 0 1 {f(x + w - r)} {f(y + h)} H{f(x + r)} "
            f"A{f(r)} {f(r)} 0 0 1 {f(x)} {f(y + h - r)} V{f(y + r)} A{f(r)} {f(r)} 0 0 1 {f(x + r)} {f(y)} Z")


def star_path(cx, cy, R, r, n=5, rot=-90):
    pts = []
    for i in range(n * 2):
        a = math.radians(rot + i * 180 / n)
        rad = R if i % 2 == 0 else r
        pts.append(f"{f(cx + rad * math.cos(a))} {f(cy + rad * math.sin(a))}")
    return "M" + " L".join(pts) + " Z"


# ---------------------------------------------------------------- icons (100x100 box)
def _refresh():
    cx, cy, r = 50, 52, 24
    a0, a1 = math.radians(-35), math.radians(235)
    p0 = (cx + r * math.cos(a0), cy + r * math.sin(a0))
    p1 = (cx + r * math.cos(a1), cy + r * math.sin(a1))
    arc = f"M{f(p0[0])} {f(p0[1])} A{r} {r} 0 1 1 {f(p1[0])} {f(p1[1])}"
    d = (-math.sin(a1), math.cos(a1))
    n = (math.cos(a1), math.sin(a1))
    tip = (p1[0] + d[0] * 17, p1[1] + d[1] * 17)
    b = (p1[0] - d[0] * 3, p1[1] - d[1] * 3)
    head = (f"M{f(tip[0])} {f(tip[1])} L{f(b[0] + n[0] * 14)} {f(b[1] + n[1] * 14)} "
            f"L{f(b[0] - n[0] * 14)} {f(b[1] - n[1] * 14)} Z")
    return [("line", arc), ("fill", head)]


def _gear():
    pts = []
    for i in range(8):
        a = i * 45
        for ang, rad in ((a - 16, 27), (a - 9, 37), (a + 9, 37), (a + 16, 27)):
            t = math.radians(ang)
            pts.append(f"{f(50 + rad * math.cos(t))} {f(50 + rad * math.sin(t))}")
    return [("fill", "M" + " L".join(pts) + " Z"), ("hole", circ(50, 50, 11))]


SPEAKER = "M20 40 H34 L52 24 V76 L34 60 H20 Z"
ICONS = {
    "close": [("line", "M29 29 L71 71 M71 29 L29 71")],
    "check": [("line", "M24 52 L43 70 L77 31")],
    "plus": [("line", "M50 24 V76 M24 50 H76")],
    "minus": [("line", "M24 50 H76")],
    "back": [("line", "M72 50 H32 M50 30 L30 50 L50 70")],
    "next": [("line", "M28 50 H68 M50 30 L70 50 L50 70")],
    "refresh": _refresh(),
    "settings": _gear(),
    "search": [("line", circ(44, 44, 19)), ("line", "M58 58 L77 77")],
    "lock": [("line", "M37 50 V38 a13 13 0 0 1 26 0 V50"), ("fill", rr(26, 46, 48, 34, 7)),
             ("hole", circ(50, 60, 5.5)), ("hole", "M47.5 61 H52.5 L53.5 71 H46.5 Z")],
    "home": [("fill", "M50 20 L82 48 H72 V80 H28 V48 H18 Z"), ("hole", rr(43, 60, 14, 20, 3))],
    "info": [("fill", circ(50, 27, 8)), ("line", "M50 46 V76")],
    "question": [("line", "M36 36 Q36 22 50 22 Q64 22 64 36 Q64 46 50 52 V58"), ("fill", circ(50, 76, 7))],
    "sound": [("fill", SPEAKER), ("line", "M64 38 Q72 50 64 62"), ("line", "M73 28 Q89 50 73 72")],
    "mute": [("fill", SPEAKER), ("line", "M64 40 L82 60 M82 40 L64 60")],
    "play": [("fill", "M34 22 L78 50 L34 78 Z")],
    "people": [("fill", circ(50, 34, 15)), ("fill", "M22 80 Q22 54 50 54 Q78 54 78 80 Z")],
    "chat": [("fill", "M22 30 Q22 22 30 22 H70 Q78 22 78 30 V58 Q78 66 70 66 H46 L32 78 V66 H30 Q22 66 22 58 Z")],
    "crown": [("fill", "M20 74 L16 32 L35 48 L50 24 L65 48 L84 32 L80 74 Z")],
    "star": [("fill", star_path(50, 52, 38, 17))],
    "bolt": [("fill", "M58 12 L24 56 H47 L40 88 L77 42 H54 Z")],
    "diamond": [("fill", "M50 14 L82 50 L50 86 L18 50 Z")],
    "heart": [("fill", "M50 82 C20 62 14 44 21 33 C28 21 44 22 50 36 C56 22 72 21 79 33 C86 44 80 62 50 82 Z")],
}


def icon(name, cx, cy, size, fill="#fff", out=OUT, lw=12, ow=10):
    k = size / 100
    o, w = [], []
    for kind, d in ICONS[name]:
        if kind == "line":
            o.append(f'<path d="{d}" fill="none" stroke="{out}" stroke-width="{lw + ow}" '
                     f'stroke-linecap="round" stroke-linejoin="round"/>')
            w.append(f'<path d="{d}" fill="none" stroke="{fill}" stroke-width="{lw}" '
                     f'stroke-linecap="round" stroke-linejoin="round"/>')
        elif kind == "fill":
            o.append(f'<path d="{d}" fill="{out}" stroke="{out}" stroke-width="{ow + 4}" stroke-linejoin="round"/>')
            w.append(f'<path d="{d}" fill="{fill}" stroke="{fill}" stroke-width="4" stroke-linejoin="round"/>')
        elif kind == "hole":
            w.append(f'<path d="{d}" fill="{out}"/>')
    return (f'<g transform="translate({f(cx - size / 2)},{f(cy - size / 2)}) scale({k:.4f})">'
            + "".join(o) + "".join(w) + "</g>")


def label(x, y, text, size, fill="#fff", stroke=OUT, sw=None, anchor="middle", font=FONT, spacing=1):
    sw = size * 0.22 if sw is None else sw
    st = f'stroke="{stroke}" stroke-width="{f(sw)}" paint-order="stroke" stroke-linejoin="round"' if sw else ""
    return (f'<text x="{f(x)}" y="{f(y)}" font-family="{font}" font-size="{f(size)}" font-weight="900" '
            f'fill="{fill}" {st} text-anchor="{anchor}" dominant-baseline="central" '
            f'letter-spacing="{spacing}">{text}</text>')


# ---------------------------------------------------------------- building blocks
def chunky_box(x, y, w, h, r, color, sw=6, depth=10, pressed=False, gloss=True):
    """A rounded slab with a solid drop 'depth' below it. (x,y,w,h) is the full footprint."""
    l, b, d = PAL[color]
    bh = h - depth
    by = y + (depth if pressed else 0)
    gid = uid("g")
    s = f"<defs>{vgrad(gid, [(0, l), (0.45, b), (1, d)])}</defs>"
    if not pressed and depth:
        s += f'<rect x="{f(x)}" y="{f(y + depth)}" width="{f(w)}" height="{f(bh)}" rx="{f(r)}" fill="{OUT}" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<rect x="{f(x)}" y="{f(by)}" width="{f(w)}" height="{f(bh)}" rx="{f(r)}" fill="url(#{gid})" stroke="{OUT}" stroke-width="{sw}"/>'
    if gloss:
        gi = sw / 2 + 5
        gh = min(bh * 0.36, 44)
        s += (f'<rect x="{f(x + gi)}" y="{f(by + gi)}" width="{f(w - 2 * gi)}" height="{f(gh)}" '
              f'rx="{f(max(min(r - gi, gh / 2), 2))}" fill="#fff" opacity="0.3"/>')
    return s, by + (bh) / 2  # markup, body centre y


def icon_button(w, h, color, ic, pressed=False):
    sw, depth = 6, 10
    pad = sw / 2 + 1
    s, cy = chunky_box(pad, pad, w - 2 * pad, h - 2 * pad, (w - 2 * pad) * 0.3, color, sw, depth, pressed)
    return s + icon(ic, w / 2, cy, (w - 2 * pad) * 0.6)


def pill_button(w, h, color, pressed=False, text=None, ic=None, depth=12):
    sw = 6
    pad = sw / 2 + 1
    bh = h - 2 * pad - depth
    s, cy = chunky_box(pad, pad, w - 2 * pad, h - 2 * pad, min(bh / 2, 46), color, sw, depth, pressed)
    if text:
        fs = bh * 0.42
        if ic:
            isz = bh * 0.55
            tw = len(text) * fs * 0.64
            start = w / 2 - (tw + isz + 18) / 2
            s += icon(ic, start + isz / 2, cy, isz)
            s += label(start + isz + 18 + tw / 2, cy, text, fs)
        else:
            s += label(w / 2, cy, text, fs)
    return s


def window(w, h, dark=False):
    sw, depth, r = 8, 14, 48
    pad = sw / 2 + 1
    x = y = pad
    bw, bh = w - 2 * pad, h - 2 * pad - depth
    body, line = (DARK, DARK_LINE) if dark else (CREAM, CREAM_D)
    s = f'<rect x="{f(x)}" y="{f(y + depth)}" width="{f(bw)}" height="{f(bh)}" rx="{r}" fill="{OUT}" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<rect x="{f(x)}" y="{f(y)}" width="{f(bw)}" height="{f(bh)}" rx="{r}" fill="{body}" stroke="{OUT}" stroke-width="{sw}"/>'
    # soft top highlight + decorative inner rule
    hl = "#3A2272" if dark else "#FFFBF2"
    s += f'<path d="{rr(x + 10, y + 10, bw - 20, 30, 30)}" fill="{hl}" opacity="0.9"/>'
    s += f'<rect x="{f(x + 14)}" y="{f(y + 14)}" width="{f(bw - 28)}" height="{f(bh - 28)}" rx="{r - 14}" fill="none" stroke="{line}" stroke-width="4"/>'
    return s


def header(w, h, color, text=None):
    sw, depth = 6, 10
    pad = sw / 2 + 1
    s, cy = chunky_box(pad, pad, w - 2 * pad, h - 2 * pad, 28, color, sw, depth)
    if text:
        s += label(w / 2, cy, text, (h - depth) * 0.48, spacing=4)
    return s


def inset_panel(w, h, dark=False):
    r = 24
    base, lip = ("#170A36", "#20104A") if dark else ("#E3C796", "#F2DEB9")
    s = f'<path d="{rr(0, 0, w, h, r)}" fill="{base}"/>'
    s += f'<path d="{rr(0, 6, w, h - 6, r)}" fill="{lip}"/>'
    return s


def input_field(w, h, placeholder=None):
    sw = 5
    pad = sw / 2 + 1
    s = f'<path d="{rr(pad, pad, w - 2 * pad, h - 2 * pad, 24)}" fill="#E4DDF0"/>'
    s += f'<path d="{rr(pad, pad + 6, w - 2 * pad, h - 2 * pad - 6, 24)}" fill="#fff"/>'
    s += f'<path d="{rr(pad, pad, w - 2 * pad, h - 2 * pad, 24)}" fill="none" stroke="{OUT}" stroke-width="{sw}"/>'
    if placeholder:
        s += icon("search", 46, h / 2 + 2, h * 0.42, fill="#B7AECB", out="#B7AECB", ow=0)
        s += label(80, h / 2 + 2, placeholder, h * 0.32, fill="#A99FC0", sw=0, anchor="start", font=FONT_SEMI, spacing=0)
    return s


def scroll_track(w, h):
    return f'<path d="{rr(0, 0, w, h, w / 2)}" fill="#170A36"/><path d="{rr(0, 4, w, h - 4, w / 2)}" fill="#22114F"/>'


def scroll_handle(w, h, color="purple"):
    sw = 4
    pad = sw / 2 + 1
    l, b, d = PAL[color]
    gid = uid("g")
    s = f'<defs><linearGradient id="{gid}" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="{l}"/><stop offset="0.5" stop-color="{b}"/><stop offset="1" stop-color="{d}"/></linearGradient></defs>'
    s += f'<path d="{rr(pad, pad, w - 2 * pad, h - 2 * pad, (w - 2 * pad) / 2)}" fill="url(#{gid})" stroke="{OUT}" stroke-width="{sw}"/>'
    for i in (-12, 0, 12):
        s += f'<line x1="{f(w * 0.32)}" x2="{f(w * 0.68)}" y1="{f(h / 2 + i)}" y2="{f(h / 2 + i)}" stroke="{OUT}" stroke-width="3" stroke-linecap="round" opacity="0.5"/>'
    return s


def card(cx, cy, w, rot, color, sym, sw=6, shadow=True):
    h = w * 1.45
    r = w * 0.13
    i = w * 0.08
    l, b, d = PAL[color]
    gid = uid("g")
    s = f'<defs>{vgrad(gid, [(0, l), (0.5, b), (1, d)])}</defs>'
    s += f'<g transform="translate({f(cx)},{f(cy)}) rotate({rot})">'
    if shadow:
        s += f'<rect x="{f(-w / 2 + w * 0.04)}" y="{f(-h / 2 + w * 0.07)}" width="{f(w)}" height="{f(h)}" rx="{f(r)}" fill="{OUT}" opacity="0.55"/>'
    s += f'<rect x="{f(-w / 2)}" y="{f(-h / 2)}" width="{f(w)}" height="{f(h)}" rx="{f(r)}" fill="#fff" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<rect x="{f(-w / 2 + i)}" y="{f(-h / 2 + i)}" width="{f(w - 2 * i)}" height="{f(h - 2 * i)}" rx="{f(r * 0.7)}" fill="url(#{gid})"/>'
    return s + "</g>"


def room_panel(w, h, color="blue", selected=False):
    pad, sw, depth, r = 10, 6, 8, 28
    x = y = pad
    bw, bh = w - 2 * pad, h - 2 * pad - depth
    l, b, d = PAL[color]
    cid, gid = uid("c"), uid("g")
    s = f'<defs><clipPath id="{cid}"><rect x="{x}" y="{y}" width="{bw}" height="{bh}" rx="{r}"/></clipPath>{vgrad(gid, [(0, l), (0.5, b), (1, d)])}</defs>'
    if selected:
        s += f'<rect x="{x}" y="{y}" width="{bw}" height="{bh + depth}" rx="{r}" fill="{PAL["yellow"][1]}" stroke="{PAL["yellow"][1]}" stroke-width="20" stroke-linejoin="round"/>'
    s += f'<rect x="{x}" y="{y + depth}" width="{bw}" height="{bh}" rx="{r}" fill="{OUT}" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<rect x="{x}" y="{y}" width="{bw}" height="{bh}" rx="{r}" fill="{"#FFFBEF" if selected else CREAM}"/>'
    s += f'<g clip-path="url(#{cid})"><rect x="{x}" y="{y}" width="28" height="{bh}" fill="url(#{gid})"/>'
    s += f'<line x1="{x + 28}" x2="{x + 28}" y1="{y}" y2="{y + bh}" stroke="{OUT}" stroke-width="4"/>'
    s += f'<rect x="{x + 30}" y="{y}" width="{bw}" height="10" fill="#fff" opacity="0.7"/></g>'
    s += f'<rect x="{x}" y="{y}" width="{bw}" height="{bh}" rx="{r}" fill="none" stroke="{OUT}" stroke-width="{sw}"/>'
    return s


def avatar(size, color, sym="star"):
    sw, depth = 5, 6
    pad = sw / 2 + 1
    d = size - 2 * pad
    rad = d / 2
    cx, cy = size / 2, pad + rad
    l, b, dk = PAL[color]
    gid = uid("g")
    s = f'<defs>{vgrad(gid, [(0, l), (0.5, b), (1, dk)])}</defs>'
    s += f'<circle cx="{f(cx)}" cy="{f(cy + depth)}" r="{f(rad)}" fill="{OUT}" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(rad)}" fill="url(#{gid})" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<ellipse cx="{f(cx)}" cy="{f(cy - rad * 0.55)}" rx="{f(rad * 0.6)}" ry="{f(rad * 0.22)}" fill="#fff" opacity="0.3"/>'
    cw = d * 0.34
    others = [c for c in ("yellow", "blue", "green", "red") if c != color]
    s += card(cx - cw * 0.45, cy + 4, cw, -14, others[0], "bolt", sw=3, shadow=False)
    s += card(cx + cw * 0.45, cy + 2, cw, 12, others[1], sym, sw=3, shadow=False)
    return s


def badge(w, h, color, text=None):
    sw, depth = 4, 4
    pad = sw / 2 + 1
    s, cy = chunky_box(pad, pad, w - 2 * pad, h - 2 * pad, (h - 2 * pad - depth) / 2, color, sw, depth, gloss=False)
    s += f'<rect x="{f(pad + 10)}" y="{f(pad + 5)}" width="{f(w - 2 * pad - 20)}" height="{f((h - depth) * 0.22)}" rx="5" fill="#fff" opacity="0.3"/>'
    if text:
        s += label(w / 2, cy + 1, text, (h - depth) * 0.42, sw=5, spacing=1.5)
    return s


def player_chip(w, h, text=None):
    sw = 4
    pad = sw / 2 + 1
    bh = h - 2 * pad
    s = f'<path d="{rr(pad, pad, w - 2 * pad, bh, bh / 2)}" fill="{DARK}" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<path d="{rr(pad + 6, pad + 4, w - 2 * pad - 12, bh * 0.3, bh * 0.15)}" fill="#fff" opacity="0.12"/>'
    s += icon("people", pad + bh / 2 + 4, h / 2, bh * 0.66, ow=8)
    if text:
        s += label(pad + bh + 6 + (w - bh - 2 * pad - 6) / 2, h / 2 + 1, text, bh * 0.5, sw=0)
    return s


def chip_plain(w, h):
    """Dark pill with no icon: 9-slice friendly (corners = the round ends), so it can be any size."""
    sw = 4
    pad = sw / 2 + 1
    bh = h - 2 * pad
    r = min(26, bh / 2)
    s = f'<path d="{rr(pad, pad, w - 2 * pad, bh, r)}" fill="{DARK}" stroke="{OUT}" stroke-width="{sw}"/>'
    s += f'<path d="{rr(pad + 8, pad + 5, w - 2 * pad - 16, 14, 7)}" fill="#fff" opacity="0.12"/>'
    return s


def small_icon(size, name, fill):
    return icon(name, size / 2, size / 2, size * 0.86, fill=fill, ow=12)


# ---------------------------------------------------------------- title screen
def title_background(w=1920, h=1080):
    rnd = random.Random(7)
    cx, cy = w / 2, h * 0.43
    rg, vg = uid("r"), uid("r")
    s = (f'<defs><radialGradient id="{rg}" cx="0.5" cy="0.43" r="0.75">'
         f'<stop offset="0" stop-color="#9B4BFF"/><stop offset="0.45" stop-color="#5A1EC2"/>'
         f'<stop offset="1" stop-color="#1F0A45"/></radialGradient>'
         f'<radialGradient id="{vg}" cx="0.5" cy="0.45" r="0.8"><stop offset="0.55" stop-color="{OUT}" stop-opacity="0"/>'
         f'<stop offset="1" stop-color="{OUT}" stop-opacity="0.65"/></radialGradient></defs>')
    s += f'<rect width="{w}" height="{h}" fill="url(#{rg})"/>'
    n = 28
    for i in range(0, n, 2):
        a0, a1 = math.radians(i * 360 / n), math.radians((i + 1) * 360 / n)
        R = 2200
        s += (f'<path d="M{cx} {cy} L{f(cx + R * math.cos(a0))} {f(cy + R * math.sin(a0))} '
              f'L{f(cx + R * math.cos(a1))} {f(cy + R * math.sin(a1))} Z" fill="#fff" opacity="0.05"/>')
    # rings
    for rad, op in ((330, 0.07), (520, 0.05), (740, 0.04)):
        s += f'<circle cx="{cx}" cy="{cy}" r="{rad}" fill="none" stroke="#fff" stroke-width="18" opacity="{op}"/>'
    cols = [PAL[c][1] for c in ("red", "yellow", "green", "blue", "orange")] + ["#fff"]
    for _ in range(80):
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        c = rnd.choice(cols)
        op = rnd.uniform(0.35, 0.8)
        if rnd.random() < 0.5:
            s += f'<rect x="{f(x)}" y="{f(y)}" width="10" height="24" rx="4" fill="{c}" opacity="{op:.2f}" transform="rotate({rnd.randint(0, 180)} {f(x + 5)} {f(y + 12)})"/>'
        else:
            s += f'<circle cx="{f(x)}" cy="{f(y)}" r="{rnd.uniform(4, 9):.1f}" fill="{c}" opacity="{op:.2f}"/>'
    for x, y, sz in [(420, 150, 46), (1520, 120, 38), (1640, 560, 30), (300, 560, 34), (960, 1030, 28)]:
        s += f'<path d="M{x} {y - sz} Q{x} {y} {x + sz} {y} Q{x} {y} {x} {y + sz} Q{x} {y} {x - sz} {y} Q{x} {y} {x} {y - sz} Z" fill="#fff" opacity="0.85"/>'
    s += f'<rect width="{w}" height="{h}" fill="url(#{vg})"/>'
    return s


def title_logo(w=1300, h=600, word=LOGO_WORD, ribbon=LOGO_RIBBON):
    cols = ["red", "yellow", "green", "blue", "purple", "orange"]
    fs = 250
    defs, spans_main, spans_shadow = "", "", ""
    rots = [-7, 5, -4, 6, -5, 4, -6]
    dys = [0, -18, 18, -18, 18, -18, 18]
    for i, ch in enumerate(word):
        l, b, d = PAL[cols[i % len(cols)]]
        gid = uid("g")
        defs += vgrad(gid, [(0.2, l), (0.55, b), (0.85, d)])
        spans_main += f'<tspan dy="{dys[i % 7]}" rotate="{rots[i % 7]}" fill="url(#{gid})">{ch}</tspan>'
        spans_shadow += f'<tspan dy="{dys[i % 7]}" rotate="{rots[i % 7]}">{ch}</tspan>'
    ty = 250
    common = f'x="{w / 2}" y="{ty}" font-family="{FONT}" font-size="{fs}" font-weight="900" text-anchor="middle" dominant-baseline="central" letter-spacing="8"'
    s = f"<defs>{defs}</defs>"
    s += f'<text {common} fill="{OUT}" stroke="{OUT}" stroke-width="30" stroke-linejoin="round" transform="translate(0,18)">{spans_shadow}</text>'
    s += f'<text {common} stroke="{OUT}" stroke-width="30" stroke-linejoin="round" paint-order="stroke">{spans_main}</text>'
    # glossy highlight on letters
    s += f'<text {common} fill="none" stroke="#fff" stroke-width="5" opacity="0.35" transform="translate(-3,-4)">{spans_shadow}</text>'
    # ribbon
    cx, cy, half = w / 2, 470, 330
    l, b, d = PAL["red"]
    gid = uid("g")
    s += f"<defs>{vgrad(gid, [(0, l), (0.5, b), (1, d)])}</defs>"
    s += f'<g transform="rotate(-3 {cx} {cy})">'
    for side in (-1, 1):
        x0 = cx + side * half
        far, near = x0 + side * 120, x0 - side * 30
        s += (f'<path d="M{near} {cy - 26} L{far} {cy - 26} L{far - side * 40} {cy + 22} L{far} {cy + 70} '
              f'L{near} {cy + 70} Z" fill="{d}" stroke="{OUT}" stroke-width="8" stroke-linejoin="round"/>')
        s += f'<path d="M{x0} {cy + 50} L{x0 - side * 30} {cy + 70} L{x0 - side * 30} {cy + 50} Z" fill="{OUT}"/>'
    s += f'<rect x="{cx - half}" y="{cy - 50}" width="{2 * half}" height="100" rx="12" fill="url(#{gid})" stroke="{OUT}" stroke-width="8"/>'
    s += f'<rect x="{cx - half + 12}" y="{cy - 40}" width="{2 * half - 24}" height="26" rx="10" fill="#fff" opacity="0.3"/>'
    s += label(cx, cy + 2, ribbon, 64, spacing=10, sw=14)
    s += "</g>"
    for x, y, sz in [(150, 120, 40), (1150, 90, 52), (1210, 330, 28), (95, 360, 26)]:
        s += f'<path d="M{x} {y - sz} Q{x} {y} {x + sz} {y} Q{x} {y} {x} {y + sz} Q{x} {y} {x - sz} {y} Q{x} {y} {x} {y - sz} Z" fill="#FFE68A" stroke="{OUT}" stroke-width="6" stroke-linejoin="round"/>'
    return s


# ---------------------------------------------------------------- composition helpers
def place(x, y, w, h, inner, vw=None, vh=None):
    vw, vh = vw or w, vh or h
    return f'<svg x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" viewBox="0 0 {vw} {vh}" overflow="visible">{inner}</svg>'


def svg_doc(w, h, inner):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{inner}</svg>'


# --- title background split into animatable layers (Title/BackgroundLayers)
BG_RAYS = 1200   # ray disc radius; covers every screen corner from the sunburst centre (960, 464)
BG_RINGS = ((330, 0.07), (520, 0.05), (740, 0.04))
RING_STROKE = 18


def bg_base(w=1920, h=1080):
    rg = uid("r")
    return (f'<defs><radialGradient id="{rg}" cx="0.5" cy="0.43" r="0.75">'
            f'<stop offset="0" stop-color="#9B4BFF"/><stop offset="0.45" stop-color="#5A1EC2"/>'
            f'<stop offset="1" stop-color="#1F0A45"/></radialGradient></defs><rect width="{w}" height="{h}" fill="url(#{rg})"/>')


def bg_vignette(w=1920, h=1080):
    vg = uid("r")
    return (f'<defs><radialGradient id="{vg}" cx="0.5" cy="0.45" r="0.8"><stop offset="0.55" stop-color="{OUT}" stop-opacity="0"/>'
            f'<stop offset="1" stop-color="{OUT}" stop-opacity="0.65"/></radialGradient></defs><rect width="{w}" height="{h}" fill="url(#{vg})"/>')


def bg_rays(n=28):
    R = BG_RAYS
    s = ""
    for i in range(0, n, 2):
        a0, a1 = math.radians(i * 360 / n), math.radians((i + 1) * 360 / n)
        s += (f'<path d="M{R} {R} L{f(R + R * math.cos(a0))} {f(R + R * math.sin(a0))} '
              f'L{f(R + R * math.cos(a1))} {f(R + R * math.sin(a1))} Z" fill="#fff" opacity="0.05"/>')
    return s


def bg_ring(rad, op):
    size = 2 * rad + RING_STROKE + 4
    return size, f'<circle cx="{size / 2}" cy="{size / 2}" r="{rad}" fill="none" stroke="#fff" stroke-width="{RING_STROKE}" opacity="{op}"/>'


def bg_sparkle(size=128):
    c, sz = size / 2, size * 0.44
    return f'<path d="M{c} {c - sz} Q{c} {c} {c + sz} {c} Q{c} {c} {c} {c + sz} Q{c} {c} {c - sz} {c} Q{c} {c} {c} {c - sz} Z" fill="#fff"/>'


def title_mockup():
    W, H = 1920, 1080
    s = title_background(W, H)
    s += place(395, 40, 1130, 521, title_logo(), 1300, 600)
    for i, (txt, col, ic) in enumerate([("PLAY ONLINE", "green", "play"), ("OPTIONS", "blue", "settings"), ("QUIT", "red", "close")]):
        s += place(730, 600 + i * 140, 460, 128, pill_button(460, 128, col, text=txt, ic=ic))
    s += place(1640, 34, 112, 120, icon_button(112, 120, "purple", "sound"))
    s += place(1770, 34, 112, 120, icon_button(112, 120, "yellow", "question"))
    s += label(40, 1040, "v0.1", 26, fill="#fff", sw=6, anchor="start")
    return svg_doc(W, H, s)


ROOMS = [
    ("Friday Night Chaos", "Mina", "3/4", "WAITING", "green", False, "blue", "red", True, True),
    ("Wild Card Club", "Jae", "4/4", "FULL", "red", False, "purple", "yellow", False, False),
    ("Chill &amp; Shuffle", "Leo", "2/6", "WAITING", "green", True, "green", "blue", False, True),
    ("Speedrun Lobby", "Ari", "5/6", "PLAYING", "orange", False, "red", "green", False, False),
]


def room_row(w, h, room):
    name, host, count, status, scol, locked, stripe, av, sel, joinable = room
    s = room_panel(w, h, stripe, selected=sel)
    cy = 10 + (h - 28) / 2
    s += place(54, cy - 49, 96, 104, avatar(96, av))
    s += label(176, cy - 16, name, 34, fill=OUT, sw=0, anchor="start", spacing=0.5)
    s += icon("crown", 190, cy + 24, 28, fill=PAL["yellow"][1], ow=14)
    s += label(212, cy + 25, f"Host: {host}", 22, fill="#6B5A8C", sw=0, anchor="start", font=FONT_SEMI, spacing=0)
    if locked:
        s += place(w - 610, cy - 26, 52, 52, small_icon(52, "lock", PAL["yellow"][1]))
    s += place(w - 540, cy - 28, 160, 56, player_chip(160, 56, count))
    s += place(w - 360, cy - 26, 160, 52, badge(160, 52, scol, status))
    s += place(w - 190, cy - 44, 170, 96, pill_button(170, 96, "green" if joinable else "gray", text="JOIN", depth=10))
    return s


def lobby_mockup():
    W, H = 1920, 1080
    s = title_background(W, H)
    s += f'<rect width="{W}" height="{H}" fill="{OUT}" opacity="0.5"/>'
    wx, wy, ww, wh = 220, 140, 1480, 900
    s += place(wx, wy, ww, wh, window(ww, wh, dark=True))
    s += place(680, wy - 54, 560, 116, header(560, 116, "purple", "LOBBY"))
    s += place(wx + ww - 92, wy - 42, 120, 128, icon_button(120, 128, "red", "close"))
    s += place(280, 262, 560, 84, input_field(560, 84, "Search rooms..."))
    s += place(860, 252, 104, 112, icon_button(104, 112, "blue", "refresh"))
    s += place(1240, 252, 400, 108, pill_button(400, 108, "green", text="CREATE ROOM", ic="plus"))
    s += place(270, 390, 1380, 610, inset_panel(1380, 610, dark=True))
    for i, room in enumerate(ROOMS):
        s += place(286, 406 + i * 146, 1300, 140, room_row(1300, 140, room))
    s += place(1604, 412, 30, 566, scroll_track(30, 566))
    s += place(1604, 418, 30, 220, scroll_handle(30, 220))
    return svg_doc(W, H, s)


def augment_mockup():
    import augments as A
    me = sys.modules[__name__]
    W, H = 1920, 1080
    s = title_background(W, H)
    s += f'<rect width="{W}" height="{H}" fill="{OUT}" opacity="0.55"/>'
    s += place(610, 40, 700, 120, header(700, 120, "purple", "CHOOSE AN AUGMENT"))
    picks = [("bronze", "QUICK HANDS", "Draw 1 extra card|at the start|of each round.", "plus"),
             ("silver", "CARD SHIELD", "Block the next|+2 played|against you.", "lock"),
             ("gold", "LUCKY STAR", "Your first card|each turn|counts double.", "star"),
             ("platinum", "OVERCHARGE", "Play two cards|of the same number|in one turn.", "bolt")]
    for i, (tier, name, desc, ic) in enumerate(picks):
        x = 70 + i * 460
        if tier == "gold":
            gs, gw, gh = A.augment_glow(tier, me)
            s += place(x - 60, 200 - 60, gw, gh, gs)
        s += place(x, 200, A.AUG_W, A.AUG_H, A.augment_card(tier, me, name, desc, ic))
        s += label(x + A.AUG_W / 2, 840, tier.upper(), 34, fill=A.TIERS[tier]["metal"][0], sw=9, spacing=4)
    s += place(780, 900, 360, 116, pill_button(360, 116, "blue", text="REROLL", ic="refresh"))
    return svg_doc(W, H, s)


def room_panel_mockup():
    W, H = 1400, 360
    s = ""
    for i, room in enumerate(ROOMS[:2]):
        s += place(50, 30 + i * 160, 1300, 140, room_row(1300, 140, room))
    return svg_doc(W, H, s)


# ---------------------------------------------------------------- asset registry
ASSETS = []  # dicts: cat, name, w, h, svg, border (l, b, r, t) or None


def add(cat, name, w, h, inner, border=None):
    ASSETS.append(dict(cat=cat, name=name, w=w, h=h, svg=svg_doc(w, h, inner), border=border))


def build_registry():
    # Title
    add("Title", "title_background", 1920, 1080, title_background())
    L = "Title/BackgroundLayers"
    add(L, "bg_base", 1920, 1080, bg_base())
    add(L, "bg_rays", 2 * BG_RAYS, 2 * BG_RAYS, bg_rays())
    for nm, (rad, op) in zip(("small", "medium", "large"), BG_RINGS):
        size, inner = bg_ring(rad, op)
        add(L, f"bg_ring_{nm}", size, size, inner)
    add(L, "bg_sparkle", 128, 128, bg_sparkle())
    add(L, "confetti_strip", 16, 36, '<rect x="2" y="2" width="12" height="32" rx="5" fill="#fff"/>')
    add(L, "confetti_dot", 24, 24, '<circle cx="12" cy="12" r="10" fill="#fff"/>')
    add(L, "bg_vignette", 1920, 1080, bg_vignette())
    add("Title", "title_logo", 1300, 600, title_logo())
    for c in ("red", "blue", "yellow", "green"):
        add("Title", f"card_{c}", 220, 300, card(110, 146, 180, 0, c, None, sw=7))

    # Windows (9-slice)
    add("Windows", "window_light", 256, 256, window(256, 256), (64, 78, 64, 64))
    add("Windows", "window_dark", 256, 256, window(256, 256, dark=True), (64, 78, 64, 64))
    for c in ("purple", "blue", "red", "green", "yellow", "orange"):
        add("Windows", f"window_header_{c}", 256, 112, header(256, 112, c), (56, 50, 56, 40))
    add("Windows", "inset_panel_light", 128, 128, inset_panel(128, 128), (32, 32, 32, 32))
    add("Windows", "inset_panel_dark", 128, 128, inset_panel(128, 128, dark=True), (32, 32, 32, 32))
    add("Windows", "input_field", 256, 84, input_field(256, 84), (34, 32, 34, 32))
    add("Windows", "scrollbar_track", 32, 128, scroll_track(32, 128), (0, 18, 0, 18))
    add("Windows", "scrollbar_handle", 32, 128, scroll_handle(32, 128), (0, 20, 0, 20))

    # Buttons
    import augments as A
    me = sys.modules[__name__]
    for tier in A.TIERS:
        add("Augments", f"augment_card_{tier}", A.AUG_W, A.AUG_H, A.augment_card(tier, me))
        gs, gw, gh = A.augment_glow(tier, me)
        add("Augments", f"augment_glow_{tier}", gw, gh, gs)

    icon_buttons = [
        ("close", "red"), ("refresh", "blue"), ("back", "yellow"), ("next", "yellow"),
        ("settings", "purple"), ("plus", "green"), ("minus", "red"), ("check", "green"),
        ("search", "blue"), ("home", "yellow"), ("info", "blue"), ("question", "yellow"),
        ("sound", "purple"), ("mute", "purple"), ("lock", "yellow"), ("play", "green"),
        ("chat", "blue"), ("people", "purple"),
    ]
    for ic, c in icon_buttons:
        add("Buttons/Icon", f"btn_{ic}", 128, 138, icon_button(128, 138, c, ic))
        add("Buttons/Icon", f"btn_{ic}_pressed", 128, 138, icon_button(128, 138, c, ic, pressed=True))
        add("Buttons/Icon", f"btn_{ic}_disabled", 128, 138, icon_button(128, 138, "gray", ic))
    for c in ("green", "blue", "red", "yellow", "purple", "orange"):
        add("Buttons/Text", f"btn_pill_{c}", 256, 120, pill_button(256, 120, c), (60, 58, 60, 46))
        add("Buttons/Text", f"btn_pill_{c}_pressed", 256, 120, pill_button(256, 120, c, pressed=True), (60, 58, 60, 46))
    add("Buttons/Text", "btn_pill_disabled", 256, 120, pill_button(256, 120, "gray"), (60, 58, 60, 46))

    # Room panel
    for c in ("blue", "green", "red", "purple", "yellow", "orange"):
        add("RoomPanel", f"room_panel_{c}", 320, 140, room_panel(320, 140, c), (64, 54, 46, 46))
    add("RoomPanel", "room_panel_selected", 320, 140, room_panel(320, 140, "blue", selected=True), (64, 54, 46, 46))
    for c in ("red", "blue", "green", "yellow"):
        add("RoomPanel", f"room_avatar_{c}", 112, 118, avatar(112, c))
    for c in ("green", "orange", "red", "blue", "purple", "gray"):
        add("RoomPanel", f"badge_{c}", 128, 52, badge(128, 52, c), (28, 26, 28, 22))
    add("RoomPanel", "player_chip", 160, 56, player_chip(160, 56), (60, 22, 30, 22))
    add("RoomPanel", "chip_plain", 128, 64, chip_plain(128, 64), (30, 30, 30, 30))
    add("RoomPanel", "icon_lock", 64, 64, small_icon(64, "lock", PAL["yellow"][1]))
    add("RoomPanel", "icon_crown", 64, 64, small_icon(64, "crown", PAL["yellow"][1]))
    add("RoomPanel", "icon_people", 64, 64, small_icon(64, "people", "#fff"))
    add("RoomPanel", "icon_star", 64, 64, small_icon(64, "star", PAL["yellow"][1]))


# ---------------------------------------------------------------- rendering
def find_chrome():
    for c in CHROME_CANDIDATES:
        if os.path.exists(c):
            return c
    sys.exit("Chrome or Edge not found; edit CHROME_CANDIDATES.")


_local = threading.local()


def render_svg(svg_text, w, h, png_path, chrome):
    if not hasattr(_local, "dir"):
        _local.dir = TMP_DIR / uuid.uuid4().hex[:8]
        _local.dir.mkdir(parents=True, exist_ok=True)
    html = _local.dir / "page.html"
    html.write_text(
        "<!DOCTYPE html><html><head><meta charset='utf-8'><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}"
        "svg{display:block}</style></head><body>" + svg_text + "</body></html>", encoding="utf-8")
    shot = _local.dir / "shot.png"
    if shot.exists():
        shot.unlink()
    cmd = [chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run",
           "--no-default-browser-check", "--disable-extensions", f"--user-data-dir={_local.dir / 'profile'}",
           "--force-device-scale-factor=1", "--default-background-color=00000000",
           f"--window-size={w},{h + 200}", f"--screenshot={shot}", html.as_uri()]
    subprocess.run(cmd, capture_output=True, timeout=120)
    if not shot.exists():
        raise RuntimeError(f"render failed: {png_path}")
    img = Image.open(shot).convert("RGBA").crop((0, 0, w, h))
    png_path.parent.mkdir(parents=True, exist_ok=True)
    img.save(png_path, optimize=True)


META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: 4096
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: {l}, y: {b}, z: {r}, w: {t}}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 4096
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
  spritePackingTag:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def write_meta(png_path, border):
    meta = png_path.with_suffix(".png.meta")
    if meta.exists():
        return
    l, b, r, t = border or (0, 0, 0, 0)
    meta.write_text(META.format(guid=uuid.uuid4().hex, l=l, b=b, r=r, t=t), encoding="utf-8")


def contact_sheet(chrome):
    """One preview image with every asset on a checkerboard, grouped by folder."""
    groups = {}
    for a in ASSETS:
        groups.setdefault(a["cat"], []).append(a)
    parts = []
    for cat, items in groups.items():
        cells = []
        for a in items:
            if a["name"] == "title_background":
                continue
            scale = min(1.0, 300 / a["w"], 220 / a["h"])
            img = (PNG_DIR / a["cat"] / f"{a['name']}.png").as_uri()
            cells.append(f"<div class='c'><img src='{img}' style='width:{a['w'] * scale:.0f}px'><span>{a['name']}</span></div>")
        parts.append(f"<h2>{cat}</h2><div class='g'>{''.join(cells)}</div>")
    html = ("<!DOCTYPE html><html><head><meta charset='utf-8'><style>"
            "body{margin:0;padding:24px 32px;background:#EDE8F5;font-family:'Segoe UI',sans-serif;width:1856px}"
            "h2{font:900 28px 'Segoe UI Black';color:#1C0E3A;margin:18px 0 10px}"
            ".g{display:flex;flex-wrap:wrap;gap:14px;align-items:flex-end}"
            ".c{display:flex;flex-direction:column;align-items:center;padding:10px;border-radius:12px;"
            "background:repeating-conic-gradient(#d9d3e6 0 25%,#f6f3fb 0 50%) 0 0/20px 20px}"
            ".c span{font-size:12px;color:#4a3d66;margin-top:6px}</style></head><body>"
            + "".join(parts) + "</body></html>")
    page = TMP_DIR / "sheet.html"
    page.write_text(html, encoding="utf-8")
    shot = TMP_DIR / "sheet_raw.png"
    subprocess.run([chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run",
                    f"--user-data-dir={TMP_DIR / 'sheet_profile'}", "--force-device-scale-factor=1",
                    "--allow-file-access-from-files", "--virtual-time-budget=5000",
                    "--window-size=1920,5000", f"--screenshot={shot}", page.as_uri()],
                   capture_output=True, timeout=180)
    img = Image.open(shot).convert("RGB")
    bg = Image.new("RGB", img.size, (0xED, 0xE8, 0xF5))
    bbox = ImageChops.difference(img, bg).getbbox()
    if bbox:
        img = img.crop((0, 0, img.width, min(img.height, bbox[3] + 24)))
    img.save(PREVIEW_DIR / "asset_sheet.png", optimize=True)


def main():
    chrome = find_chrome()
    build_registry()
    TMP_DIR.mkdir(parents=True, exist_ok=True)
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

    # python generate_ui.py --only chip_plain,icon_people  -> render just those sprites
    only = None
    if "--only" in sys.argv:
        only = set(sys.argv[sys.argv.index("--only") + 1].split(","))

    jobs = []
    for a in ASSETS:
        if only and a["name"] not in only:
            continue
        svg_path = SVG_DIR / a["cat"] / f"{a['name']}.svg"
        svg_path.parent.mkdir(parents=True, exist_ok=True)
        svg_path.write_text(a["svg"], encoding="utf-8")
        jobs.append((a["svg"], a["w"], a["h"], PNG_DIR / a["cat"] / f"{a['name']}.png", a["border"]))
    previews = [("title_screen_mockup", title_mockup(), 1920, 1080),
                ("lobby_mockup", lobby_mockup(), 1920, 1080),
                ("room_panel_mockup", room_panel_mockup(), 1400, 360),
                ("augment_choice_mockup", augment_mockup(), 1920, 1080)]
    for name, svg, w, h in ([] if only else previews):
        (SVG_DIR / "Previews").mkdir(parents=True, exist_ok=True)
        (SVG_DIR / "Previews" / f"{name}.svg").write_text(svg, encoding="utf-8")
        jobs.append((svg, w, h, PREVIEW_DIR / f"{name}.png", "preview"))

    def run(job):
        svg, w, h, png, border = job
        render_svg(svg, w, h, png, chrome)
        if border != "preview":
            write_meta(png, border)
        return png

    with ThreadPoolExecutor(max_workers=6) as ex:
        for i, p in enumerate(ex.map(run, jobs), 1):
            print(f"[{i}/{len(jobs)}] {p.relative_to(ROOT)}")
    shutil.rmtree(TMP_DIR, ignore_errors=True)
    if only:
        print(f"done: {len(jobs)} sprites")
        return
    contact_sheet(chrome)

    # README with the slice table
    lines = ["# FunkyUNO UI sprites", "",
             "Generated by `ArtSource/UI/generate_ui.py` (edit + re-run to tweak colours, text, sizes).",
             "PNGs live in `Assets/Art/UI`, editable SVG sources in `ArtSource/UI/svg`, mockups in `ArtSource/UI/previews`.",
             "", "Each PNG ships with a `.meta` that imports it as a **Sprite (Single, Full Rect mesh)** with the 9-slice",
             "borders below already set. On a UI `Image`, set **Image Type = Sliced** for anything with a border.", "",
             "| Sprite | Size | 9-slice border (L, B, R, T) |", "|---|---|---|"]
    for a in ASSETS:
        b = ", ".join(map(str, a["border"])) if a["border"] else "—"
        lines.append(f"| `{a['cat']}/{a['name']}` | {a['w']}×{a['h']} | {b} |")
    (HERE / "README.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"done: {len(ASSETS)} sprites + {len(previews)} mockups")


if __name__ == "__main__":
    main()
