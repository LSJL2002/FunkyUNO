"""Renders ArtSource/UI/previews/text_styles.png: the game fonts on the real UI pieces,
approximating the TMP presets made by Tools > Funky Cards > Build Text Package."""
import subprocess
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import generate_ui as g  # noqa: E402
import augments as A  # noqa: E402

FONTS = g.ROOT / "Assets" / "3.Art" / "Fonts"
TITLE = "'Lilita One'"
BODY = "'Fredoka SB'"
BOLD = "'Fredoka B'"


def t(x, y, text, size, font, fill="#fff", outline=0.0, shadow=0.0, anchor="middle"):
    """outline / shadow are fractions of the font size, like the TMP presets."""
    s = ""
    common = (f'x="{x}" y="{y}" font-family="{font}" font-size="{size}" text-anchor="{anchor}" '
              f'dominant-baseline="central" stroke-linejoin="round"')
    if shadow:
        s += (f'<text {common} fill="{g.OUT}" stroke="{g.OUT}" stroke-width="{size * outline * 2:.1f}" '
              f'transform="translate(0,{size * shadow:.1f})">{text}</text>')
    st = f'stroke="{g.OUT}" stroke-width="{size * outline * 2:.1f}" paint-order="stroke"' if outline else ""
    return s + f'<text {common} fill="{fill}" {st}>{text}</text>'


def build():
    W, H = 1600, 1180
    s = (f"<style>@font-face{{font-family:'Lilita One';src:url('{(FONTS / 'LilitaOne-Regular.ttf').as_uri()}')}}"
         f"@font-face{{font-family:'Fredoka SB';src:url('{(FONTS / 'Fredoka-SemiBold.ttf').as_uri()}')}}"
         f"@font-face{{font-family:'Fredoka B';src:url('{(FONTS / 'Fredoka-Bold.ttf').as_uri()}')}}</style>")
    s += g.title_background(W, H)
    s += f'<rect width="{W}" height="{H}" fill="{g.OUT}" opacity="0.45"/>'

    # Title preset
    s += t(W / 2, 90, "FUNKY CARDS", 110, TITLE, outline=0.09, shadow=0.08)
    s += t(W / 2, 170, "Lilita One SDF - Title", 26, BODY, fill="#E8DDFF")

    # Header + buttons (Button preset)
    s += g.place(80, 230, 560, 116, g.header(560, 116, "purple"))
    s += t(360, 230 + 52, "LOBBY", 60, TITLE, outline=0.08, shadow=0.05)
    for i, (txt, col) in enumerate([("PLAY ONLINE", "green"), ("OPTIONS", "blue"), ("QUIT", "red")]):
        x = 700 + i * 300
        s += g.place(x, 236, 280, 108, g.pill_button(280, 108, col))
        s += t(x + 140, 236 + 46, txt, 40 if len(txt) < 9 else 34, TITLE, outline=0.08, shadow=0.05)
    s += t(W / 2, 370, "Lilita One SDF - Button", 24, BODY, fill="#E8DDFF")

    # Room panel: Lilita Dark name, Fredoka Muted host, badges + chip
    py = 410
    s += g.place(80, py, 1440, 140, g.room_panel(1440, 140, "blue"))
    s += g.place(134, py + 17, 96, 104, g.avatar(96, "red"))
    s += t(256, py + 50, "Friday Night Chaos", 40, TITLE, fill=g.OUT, anchor="start")
    s += t(256, py + 92, "Host: Mina", 26, BODY, fill="#6B5A8C", anchor="start")
    s += g.place(880, py + 38, 170, 56, g.player_chip(170, 56))
    s += t(985, py + 66, "3/4", 30, TITLE, outline=0.06)
    s += g.place(1080, py + 40, 170, 52, g.badge(170, 52, "green"))
    s += t(1165, py + 64, "WAITING", 26, TITLE, outline=0.07)
    s += g.place(1290, py + 22, 200, 96, g.pill_button(200, 96, "green", depth=10))
    s += t(1390, py + 62, "JOIN", 40, TITLE, outline=0.08, shadow=0.05)
    s += t(W / 2, py + 165, "Name: Lilita One SDF - Dark   ·   Host: Fredoka SemiBold SDF - Muted   ·   Badge/chip: Lilita One SDF - Badge",
           22, BODY, fill="#E8DDFF")

    # Dark window body text + augment card
    wy = 620
    s += g.place(80, wy, 880, 520, g.window(880, 520, dark=True))
    s += t(130, wy + 70, "How to play", 44, TITLE, outline=0.08, shadow=0.05, anchor="start")
    lines = ["Match the colour or the number of the", "card on top of the pile. Can't play?",
             "Draw one! First to empty their hand wins", "the round and picks an augment."]
    for i, line in enumerate(lines):
        s += t(130, wy + 140 + i * 44, line, 30, BODY, fill="#F4ECFF", anchor="start")
    s += t(130, wy + 340, "Fredoka Bold - Outline", 34, BOLD, outline=0.07, anchor="start")
    s += t(130, wy + 420, "Body: Fredoka SemiBold SDF - Light", 22, BODY, fill="#B9AEDB", anchor="start")

    sc = 0.86
    s += g.place(1040, wy - 20, A.AUG_W * sc, A.AUG_H * sc, A.augment_card("gold", g), A.AUG_W, A.AUG_H)
    cx = 1040 + A.AUG_W * sc / 2
    s += t(cx, wy - 20 + (6 + 330 + 2) * sc, "LUCKY STAR", 34, TITLE, outline=0.08)
    for i, line in enumerate(["Your first card", "each turn", "counts double."]):
        s += t(cx, wy - 20 + (6 + 384 + 75) * sc + (i - 1) * 28, line, 23, BODY, fill="#F4ECFF")
    return g.svg_doc(W, H, s), W, H


def main():
    svg, w, h = build()
    tmp = g.HERE / ".render_tmp"
    tmp.mkdir(exist_ok=True)
    page = tmp / "text.html"
    page.write_text("<!DOCTYPE html><html><head><meta charset='utf-8'><style>html,body{margin:0;overflow:hidden}"
                    "svg{display:block}</style></head><body>" + svg + "</body></html>", encoding="utf-8")
    shot = tmp / "text.png"
    subprocess.run([g.find_chrome(), "--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run",
                    f"--user-data-dir={tmp / 'profile'}", "--force-device-scale-factor=1",
                    "--allow-file-access-from-files", "--virtual-time-budget=4000",
                    f"--window-size={w},{h + 200}", f"--screenshot={shot}", page.as_uri()],
                   capture_output=True, timeout=120)
    out = g.PREVIEW_DIR / "text_styles.png"
    Image.open(shot).convert("RGB").crop((0, 0, w, h)).save(out, optimize=True)
    import shutil
    shutil.rmtree(tmp, ignore_errors=True)
    print(out)


if __name__ == "__main__":
    main()
