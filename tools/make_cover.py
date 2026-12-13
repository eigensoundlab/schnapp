"""Renders docs/images/schnapp-cover.png (1280x640): GitHub social preview and OpenUPM featured image.

All artwork is original: Schnapp's generic device frame, an invented game scene and a capture record card.
Usage: pip install cairocffi && python tools/make_cover.py [output.png]
Fonts: Inter Display (title), Inter (text), DejaVu Sans Mono (record card).
"""
import math
import sys

import cairocffi as cairo

W, H = 1280, 640
OUT = sys.argv[1] if len(sys.argv) > 1 else "docs/images/schnapp-cover.png"

BG_TOP = (0.059, 0.078, 0.125)
BG_BOTTOM = (0.106, 0.137, 0.208)
ACCENT = (1.0, 0.70, 0.28)       # warm amber
ACCENT2 = (0.33, 0.85, 0.80)     # teal
TEXT = (0.95, 0.96, 0.98)
MUTED = (0.62, 0.67, 0.76)


def rgb(ctx, c, a=1.0):
    ctx.set_source_rgba(c[0], c[1], c[2], a)


def rounded(ctx, x, y, w, h, r):
    ctx.new_sub_path()
    ctx.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    ctx.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    ctx.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    ctx.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    ctx.close_path()


def soft_shadow(ctx, x, y, w, h, r, spread=28, alpha=0.45, dy=18):
    # Stacked translucent rounded rects approximate a blurred shadow.
    steps = 14
    for i in range(steps):
        t = i / (steps - 1)
        grow = spread * (1 - t)
        rounded(ctx, x - grow, y - grow + dy, w + 2 * grow, h + 2 * grow, r + grow)
        ctx.set_source_rgba(0, 0, 0, alpha / steps * (0.4 + t))
        ctx.fill()


def text(ctx, s, x, y, size, color, family="Inter", weight=cairo.FONT_WEIGHT_NORMAL, alpha=1.0, spacing=0.0):
    ctx.select_font_face(family, cairo.FONT_SLANT_NORMAL, weight)
    ctx.set_font_size(size)
    rgb(ctx, color, alpha)
    if spacing == 0.0:
        ctx.move_to(x, y)
        ctx.show_text(s)
        return ctx.text_extents(s)[4]
    cx = x
    for ch in s:
        ctx.move_to(cx, y)
        ctx.show_text(ch)
        cx += ctx.text_extents(ch)[4] + spacing
    return cx - x


def game_scene(ctx, x, y, w, h):
    ctx.save()
    ctx.rectangle(x, y, w, h)
    ctx.clip()
    # Sky
    sky = cairo.LinearGradient(0, y, 0, y + h)
    sky.add_color_stop_rgb(0.0, 0.16, 0.18, 0.42)
    sky.add_color_stop_rgb(0.55, 0.93, 0.47, 0.42)
    sky.add_color_stop_rgb(1.0, 1.0, 0.78, 0.48)
    ctx.set_source(sky)
    ctx.paint()
    # Sun with glow
    sx, sy = x + w * 0.66, y + h * 0.56
    glow = cairo.RadialGradient(sx, sy, 10, sx, sy, h * 0.55)
    glow.add_color_stop_rgba(0, 1.0, 0.93, 0.70, 0.55)
    glow.add_color_stop_rgba(1, 1.0, 0.80, 0.55, 0.0)
    ctx.set_source(glow)
    ctx.paint()
    ctx.arc(sx, sy, h * 0.13, 0, 2 * math.pi)
    ctx.set_source_rgb(1.0, 0.95, 0.80)
    ctx.fill()
    # Stars
    for i, (fx, fy, r) in enumerate([(0.08, 0.10, 1.6), (0.21, 0.06, 1.2), (0.36, 0.15, 1.4), (0.52, 0.07, 1.1),
                                     (0.81, 0.12, 1.5), (0.92, 0.05, 1.2), (0.13, 0.24, 1.0), (0.71, 0.20, 1.0)]):
        ctx.arc(x + w * fx, y + h * fy, r, 0, 2 * math.pi)
        ctx.set_source_rgba(1, 1, 1, 0.75)
        ctx.fill()

    def ridge(points, color, base):
        ctx.move_to(x, y + h)
        for fx, fy in points:
            ctx.line_to(x + w * fx, y + h * fy)
        ctx.line_to(x + w, y + h)
        ctx.close_path()
        ctx.set_source_rgb(*color)
        ctx.fill()

    ridge([(0, 0.62), (0.12, 0.50), (0.24, 0.58), (0.38, 0.42), (0.52, 0.56), (0.63, 0.50), (0.78, 0.60), (0.90, 0.47), (1, 0.55)],
          (0.42, 0.26, 0.45), None)
    ridge([(0, 0.74), (0.15, 0.66), (0.30, 0.72), (0.46, 0.62), (0.60, 0.70), (0.76, 0.64), (0.88, 0.71), (1, 0.66)],
          (0.24, 0.17, 0.33), None)
    ridge([(0, 0.86), (0.20, 0.80), (0.42, 0.85), (0.62, 0.79), (0.84, 0.84), (1, 0.80)],
          (0.11, 0.10, 0.20), None)
    # Tower and banner silhouette on the near ridge
    tx = x + w * 0.24
    ctx.rectangle(tx, y + h * 0.60, w * 0.035, h * 0.24)
    ctx.set_source_rgb(0.11, 0.10, 0.20)
    ctx.fill()
    ctx.move_to(tx - w * 0.008, y + h * 0.60)
    ctx.line_to(tx + w * 0.0175, y + h * 0.52)
    ctx.line_to(tx + w * 0.043, y + h * 0.60)
    ctx.close_path()
    ctx.fill()
    ctx.move_to(tx + w * 0.0175, y + h * 0.52)
    ctx.line_to(tx + w * 0.0175, y + h * 0.46)
    ctx.set_line_width(1.5)
    ctx.stroke()
    ctx.move_to(tx + w * 0.0175, y + h * 0.46)
    ctx.line_to(tx + w * 0.05, y + h * 0.475)
    ctx.line_to(tx + w * 0.0175, y + h * 0.49)
    rgb(ctx, ACCENT)
    ctx.fill()
    # Lit window
    ctx.rectangle(tx + w * 0.012, y + h * 0.66, w * 0.011, h * 0.03)
    ctx.set_source_rgb(1.0, 0.82, 0.45)
    ctx.fill()
    ctx.restore()


def viewfinder(ctx, x, y, w, h, arm=26, color=ACCENT):
    rgb(ctx, color, 0.95)
    ctx.set_line_width(3)
    ctx.set_line_cap(cairo.LINE_CAP_ROUND)
    for cx, cy, dx, dy in ((x, y, 1, 1), (x + w, y, -1, 1), (x, y + h, 1, -1), (x + w, y + h, -1, -1)):
        ctx.move_to(cx + dx * arm, cy)
        ctx.line_to(cx, cy)
        ctx.line_to(cx, cy + dy * arm)
        ctx.stroke()


def record_card(ctx, x, y, w, h):
    soft_shadow(ctx, x, y, w, h, 14, spread=20, alpha=0.55, dy=12)
    rounded(ctx, x, y, w, h, 14)
    ctx.set_source_rgba(0.075, 0.09, 0.14, 0.96)
    ctx.fill_preserve()
    ctx.set_source_rgba(1, 1, 1, 0.10)
    ctx.set_line_width(1)
    ctx.stroke()
    # Header
    for i, c in enumerate([(1.0, 0.37, 0.34), (1.0, 0.74, 0.18), (0.16, 0.79, 0.25)]):
        ctx.arc(x + 20 + i * 15, y + 20, 4.2, 0, 2 * math.pi)
        ctx.set_source_rgba(c[0], c[1], c[2], 0.9)
        ctx.fill()
    text(ctx, "level1.png.schnapp.json", x + 72, y + 25, 13, MUTED, family="DejaVu Sans Mono")
    ctx.move_to(x, y + 40)
    ctx.line_to(x + w, y + 40)
    ctx.set_source_rgba(1, 1, 1, 0.08)
    ctx.stroke()

    key = (0.55, 0.78, 1.0)
    val = (0.98, 0.80, 0.52)
    num = (0.70, 0.90, 0.62)
    lines = [
        [("{", MUTED)],
        [('  "engine": ', key), ('"Unity 6000.6"', val), (",", MUTED)],
        [('  "scene": ', key), ('"Level1"', val), (",", MUTED)],
        [('  "preset": ', key), ('"desktop-1080p"', val), (",", MUTED)],
        [('  "camera": ', key), ("[12.5, 3.2, -8]", num), (",", MUTED)],
        [('  "commit": ', key), ('"a1b2c3d"', val), (",", MUTED)],
        [('  "alt": ', key), ('"Sunset over the hills"', val)],
        [("}", MUTED)],
    ]
    ly = y + 64
    for line in lines:
        lx = x + 20
        for s, c in line:
            lx += text(ctx, s, lx, ly, 14, c, family="DejaVu Sans Mono")
        ly += 20


def chip(ctx, label, x, y, color):
    ctx.select_font_face("Inter", cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD)
    ctx.set_font_size(15)
    tw = ctx.text_extents(label)[4]
    w, h = tw + 30, 34
    rounded(ctx, x, y, w, h, h / 2)
    rgb(ctx, color, 0.12)
    ctx.fill_preserve()
    rgb(ctx, color, 0.55)
    ctx.set_line_width(1.2)
    ctx.stroke()
    rgb(ctx, color)
    ctx.move_to(x + 15, y + 22.5)
    ctx.show_text(label)
    return w


def main():
    surface = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    ctx = cairo.Context(surface)
    ctx.set_antialias(cairo.ANTIALIAS_BEST)

    bg = cairo.LinearGradient(0, 0, 0, H)
    bg.add_color_stop_rgb(0, *BG_TOP)
    bg.add_color_stop_rgb(1, *BG_BOTTOM)
    ctx.set_source(bg)
    ctx.paint()
    # Glows behind the device
    for (gx, gy, r, c, a) in ((930, 250, 420, ACCENT, 0.16), (1120, 520, 320, ACCENT2, 0.12)):
        g = cairo.RadialGradient(gx, gy, 0, gx, gy, r)
        g.add_color_stop_rgba(0, c[0], c[1], c[2], a)
        g.add_color_stop_rgba(1, c[0], c[1], c[2], 0)
        ctx.set_source(g)
        ctx.paint()
    # Subtle dot grid
    ctx.set_source_rgba(1, 1, 1, 0.035)
    for gx in range(20, W, 32):
        for gy in range(20, H, 32):
            ctx.arc(gx, gy, 1.1, 0, 2 * math.pi)
            ctx.fill()

    # Left column
    left = 84
    text(ctx, "OPEN SOURCE  ·  UNITY 6+", left, 178, 15, ACCENT, weight=cairo.FONT_WEIGHT_BOLD, spacing=1.6)
    text(ctx, "Schnapp", left - 4, 284, 112, TEXT, family="Inter Display", weight=cairo.FONT_WEIGHT_BOLD)
    text(ctx, "Clean, context-rich snapshots", left, 338, 30, TEXT, alpha=0.92)
    text(ctx, "for game & app development", left, 376, 30, TEXT, alpha=0.92)
    cx = left
    for label, color in (("Store sizes", ACCENT), ("Capture records", ACCENT2), ("Device frames", ACCENT)):
        cx += chip(ctx, label, cx, 412, color) + 10
    cx = left
    for label, color in (("OBS-ready", ACCENT2), ("Devlogs", ACCENT), ("Research", ACCENT2)):
        cx += chip(ctx, label, cx, 456, color) + 10
    text(ctx, "eigensound.com   ·   Apache-2.0   ·   doi.org/10.5281/zenodo.25169098", left, 556, 15, MUTED)

    # Device (Schnapp's generic frame) with viewfinder
    dx, dy, dw, dh = 650, 118, 548, 318
    bezel, r_screen = 16, 18
    soft_shadow(ctx, dx, dy, dw, dh, r_screen + bezel, spread=34, alpha=0.6, dy=22)
    body = cairo.LinearGradient(0, dy, 0, dy + dh)
    body.add_color_stop_rgb(0, 0.22, 0.24, 0.29)
    body.add_color_stop_rgb(1, 0.07, 0.08, 0.10)
    rounded(ctx, dx, dy, dw, dh, r_screen + bezel)
    ctx.set_source(body)
    ctx.fill()
    rounded(ctx, dx + 1, dy + 1, dw - 2, dh - 2, r_screen + bezel - 1)
    ctx.set_source_rgba(1, 1, 1, 0.14)
    ctx.set_line_width(1.5)
    ctx.stroke()
    sx, sy, sw, sh = dx + bezel, dy + bezel, dw - 2 * bezel, dh - 2 * bezel
    ctx.save()
    rounded(ctx, sx, sy, sw, sh, r_screen)
    ctx.clip()
    game_scene(ctx, sx, sy, sw, sh)
    ctx.restore()
    viewfinder(ctx, dx - 22, dy - 22, dw + 44, dh + 44, arm=30)
    # Capture size label above the viewfinder
    text(ctx, "1920 × 1080  ·  2× supersampled", dx - 22, dy - 36, 13, MUTED, family="DejaVu Sans Mono")

    record_card(ctx, 628, 368, 372, 224)

    surface.write_to_png(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
