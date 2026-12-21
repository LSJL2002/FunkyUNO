"""Augment card frames (bronze / silver / gold / platinum). Imported by generate_ui.py."""
import math

TIERS = {
    # metal gradient stops, body inner/outer, gem colour, glow colour, pip count
    "bronze": dict(metal=["#FFD3A8", "#D9894A", "#FFE2C4", "#B5652E", "#7A3E17"], light="#FFE2C4", dark="#7A3E17",
                   body=("#6A3620", "#1F0E08"), gem="#FF8A3D", glow="#FF9A50", pips=1),
    "silver": dict(metal=["#FFFFFF", "#B8C2D2", "#F2F5FA", "#95A0B3", "#5E6878"], light="#FFFFFF", dark="#5E6878",
                   body=("#3A4A70", "#10152A"), gem="#D8ECFF", glow="#CFE3FF", pips=2),
    "gold": dict(metal=["#FFF3B0", "#F2B21B", "#FFF6C8", "#D99000", "#9A5F00"], light="#FFF6C8", dark="#9A5F00",
                 body=("#7A5208", "#241503"), gem="#FFE14D", glow="#FFD23F", pips=3),
    "platinum": dict(metal=["#F4FFFF", "#9FE6F2", "#D7C4FF", "#FFC8F0", "#7FA4E8"], light="#F4FFFF", dark="#5A6FC0",
                     body=("#3B3494", "#0E0B30"), gem="#9AF6FF", glow="#A8F0FF", pips=4),
}

AUG_W, AUG_H = 400, 600


def _oct(x, y, w, h, c):
    return (f"M{x + c} {y} H{x + w - c} L{x + w} {y + c} V{y + h - c} L{x + w - c} {y + h} "
            f"H{x + c} L{x} {y + h - c} V{y + c} Z")


def augment_card(tier, h_mod, name=None, desc=None, ic=None):
    """h_mod: the generate_ui module (for OUT, uid, icon, label helpers)."""
    g = h_mod
    T = TIERS[tier]
    OUT = g.OUT
    w, h = AUG_W, AUG_H
    pad, depth, c = 6, 12, 42
    x0, y0, cw, ch = pad, pad, w - 2 * pad, h - 2 * pad - depth
    mid, bid, cid, rid, sid = g.uid("m"), g.uid("b"), g.uid("c"), g.uid("r"), g.uid("s")
    m = T["metal"]
    stops = "".join(f'<stop offset="{i / 4}" stop-color="{col}"/>' for i, col in enumerate(m))
    s = (f'<defs><linearGradient id="{mid}" x1="0" y1="0" x2="1" y2="1">{stops}</linearGradient>'
         f'<radialGradient id="{bid}" cx="0.5" cy="0.32" r="0.75"><stop offset="0" stop-color="{T["body"][0]}"/>'
         f'<stop offset="1" stop-color="{T["body"][1]}"/></radialGradient>'
         f'<radialGradient id="{rid}" cx="0.5" cy="0.45" r="0.55"><stop offset="0" stop-color="{T["glow"]}" stop-opacity="0.55"/>'
         f'<stop offset="1" stop-color="{T["glow"]}" stop-opacity="0"/></radialGradient>'
         f'<linearGradient id="{sid}" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#fff" stop-opacity="0"/>'
         f'<stop offset="0.5" stop-color="#fff" stop-opacity="0.35"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient>'
         f'<clipPath id="{cid}"><path d="{_oct(x0 + 22, y0 + 22, cw - 44, ch - 44, c - 12)}"/></clipPath></defs>')
    # shadow + metal frame
    s += f'<path d="{_oct(x0, y0 + depth, cw, ch, c)}" fill="{OUT}" stroke="{OUT}" stroke-width="7" stroke-linejoin="round"/>'
    s += f'<path d="{_oct(x0, y0, cw, ch, c)}" fill="url(#{mid})" stroke="{OUT}" stroke-width="7" stroke-linejoin="round"/>'
    s += f'<path d="{_oct(x0 + 9, y0 + 9, cw - 18, ch - 18, c - 5)}" fill="none" stroke="{T["light"]}" stroke-width="3" opacity="0.8"/>'
    # inner body
    s += f'<path d="{_oct(x0 + 22, y0 + 22, cw - 44, ch - 44, c - 12)}" fill="url(#{bid})" stroke="{OUT}" stroke-width="5"/>'
    icx, icy, ir = w / 2, y0 + 190, 96
    inner = ""
    for i in range(0, 24, 2):
        a0, a1 = math.radians(i * 15), math.radians((i + 1) * 15)
        R = 600
        inner += (f'<path d="M{icx} {icy} L{icx + R * math.cos(a0):.1f} {icy + R * math.sin(a0):.1f} '
                  f'L{icx + R * math.cos(a1):.1f} {icy + R * math.sin(a1):.1f} Z" fill="{T["glow"]}" opacity="0.07"/>')
    inner += f'<rect x="0" y="0" width="{w}" height="{h}" fill="url(#{rid})"/>'
    if tier == "platinum":
        for sx, sy, sz in ((90, 110, 14), (318, 140, 18), (110, 300, 10), (300, 300, 12), (200, 70, 9)):
            inner += (f'<path d="M{sx} {sy - sz} Q{sx} {sy} {sx + sz} {sy} Q{sx} {sy} {sx} {sy + sz} '
                      f'Q{sx} {sy} {sx - sz} {sy} Q{sx} {sy} {sx} {sy - sz} Z" fill="#fff" opacity="0.9"/>')
    s += f'<g clip-path="url(#{cid})">{inner}</g>'
    # icon socket
    s += f'<circle cx="{icx}" cy="{icy + 6}" r="{ir + 10}" fill="{OUT}"/>'
    s += f'<circle cx="{icx}" cy="{icy}" r="{ir}" fill="url(#{mid})" stroke="{OUT}" stroke-width="6"/>'
    s += f'<circle cx="{icx}" cy="{icy}" r="{ir - 16}" fill="{T["body"][1]}" stroke="{OUT}" stroke-width="5"/>'
    s += f'<circle cx="{icx}" cy="{icy}" r="{ir - 20}" fill="url(#{rid})"/>'
    s += f'<path d="M{icx - ir + 26} {icy - 20} A{ir - 26} {ir - 26} 0 0 1 {icx + 20} {icy - ir + 26}" fill="none" stroke="#fff" stroke-width="6" stroke-linecap="round" opacity="0.35"/>'
    if ic:
        s += g.icon(ic, icx, icy, 100, fill="#fff")
    # tier pips tab on top edge
    n = T["pips"]
    tw = 34 + n * 30
    s += f'<rect x="{w / 2 - tw / 2}" y="{y0 - 2}" width="{tw}" height="40" rx="14" fill="url(#{mid})" stroke="{OUT}" stroke-width="5"/>'
    for i in range(n):
        px = w / 2 - (n - 1) * 15 + i * 30
        py = y0 + 18
        s += (f'<path d="M{px} {py - 11} L{px + 10} {py} L{px} {py + 11} L{px - 10} {py} Z" fill="{T["gem"]}" '
              f'stroke="{OUT}" stroke-width="3.5" stroke-linejoin="round"/>')
        s += f'<path d="M{px} {py - 7} L{px + 5} {py - 1} L{px} {py} Z" fill="#fff" opacity="0.8"/>'
    # name banner (wider than the body, notched ends)
    by, bh = y0 + 330, 66
    bx0, bx1 = x0 + 4, x0 + cw - 4
    s += (f'<path d="M{bx0 - 2} {by - bh / 2 + 6} H{bx1 + 2} L{bx1 - 14} {by + 6} L{bx1 + 2} {by + bh / 2 + 6} '
          f'H{bx0 - 2} L{bx0 + 14} {by + 6} Z" fill="{OUT}"/>')
    s += (f'<path d="M{bx0} {by - bh / 2} H{bx1} L{bx1 - 16} {by} L{bx1} {by + bh / 2} H{bx0} L{bx0 + 16} {by} Z" '
          f'fill="url(#{mid})" stroke="{OUT}" stroke-width="5" stroke-linejoin="round"/>')
    s += f'<rect x="{bx0 + 24}" y="{by - bh / 2 + 7}" width="{bx1 - bx0 - 48}" height="14" rx="6" fill="#fff" opacity="0.35"/>'
    if name:
        s += g.label(w / 2, by + 2, name, 34, sw=9, spacing=1.5)
    # description well
    dx, dy, dw, dh = x0 + 40, y0 + 384, cw - 80, 150
    s += f'<rect x="{dx}" y="{dy}" width="{dw}" height="{dh}" rx="18" fill="{OUT}" opacity="0.55"/>'
    s += f'<rect x="{dx}" y="{dy}" width="{dw}" height="{dh}" rx="18" fill="none" stroke="{T["dark"]}" stroke-width="3"/>'
    if desc:
        lines = desc.split("|")
        for i, line in enumerate(lines):
            ly = dy + dh / 2 + (i - (len(lines) - 1) / 2) * 32
            s += g.label(w / 2, ly, line, 23, fill="#F4ECFF", sw=0, font=g.FONT_SEMI, spacing=0)
    # sheen across the frame
    s += (f'<path d="M{x0 + 40} {y0} L{x0 + 110} {y0} L{x0} {y0 + 110} L{x0} {y0 + 40} Z" fill="url(#{sid})" opacity="0.9"/>')
    return s


def augment_glow(tier, h_mod):
    """Soft halo to put behind a hovered / selected augment card."""
    T = TIERS[tier]
    fid = h_mod.uid("f")
    w, h = AUG_W + 120, AUG_H + 120
    return (f'<defs><filter id="{fid}" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="22"/></filter></defs>'
            f'<path d="{_oct(60, 60, AUG_W - 12, AUG_H - 24, 42)}" fill="{T["glow"]}" opacity="0.9" filter="url(#{fid})"/>'
            f'<path d="{_oct(60, 60, AUG_W - 12, AUG_H - 24, 42)}" fill="none" stroke="{T["glow"]}" stroke-width="10" filter="url(#{fid})"/>'), w, h
