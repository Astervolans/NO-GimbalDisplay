"""Renders the documentation preview images from the geometry dumped by the core tests.

Run after `dotnet run --project tests/CoreTests`:
    python tools/make_preview.py
"""
from __future__ import annotations

import csv
import math
import os
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
PREVIEW = ROOT / "tests" / "CoreTests" / "bin" / "Release" / "net10.0" / "preview"
DOCS = ROOT / "docs"
DOCS.mkdir(exist_ok=True)

FONT_PATH = Path(r"C:\Windows\Fonts\consola.ttf")
FONT_BOLD = Path(r"C:\Windows\Fonts\consolab.ttf")

BG = (7, 12, 16)
PANEL_BG = (4, 11, 15, 214)
ACCENT = (140, 255, 168)
TEXT = (188, 232, 198)
DIM = (110, 160, 126)
FILL = (46, 158, 66, 128)
EDGE = (92, 255, 122, 255)
GRID = (66, 173, 82, 170)


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    path = FONT_BOLD if bold and FONT_BOLD.exists() else FONT_PATH
    if not path.exists():
        return ImageFont.load_default(size=size)
    return ImageFont.truetype(str(path), size)


def load_mask() -> Image.Image:
    mask = Image.open(PREVIEW / "coverage.pgm").convert("L")
    return mask


def plot_image(mask: Image.Image, size: tuple[int, int]) -> Image.Image:
    width, height = size
    source = mask.resize(size, Image.Resampling.NEAREST)
    src = source.load()
    raw = mask.load()
    mw, mh = mask.size

    image = Image.new("RGBA", size, (0, 0, 0, 0))
    pixels = image.load()

    def inside(x: int, y: int) -> bool:
        if x < 0 or y < 0 or x >= mw or y >= mh:
            return False
        return raw[x, y] > 127

    for y in range(height):
        for x in range(width):
            if not src[x, y]:
                continue
            # Map back to the source mask to test edges.
            sx = int(x * mw / width)
            sy = int(y * mh / height)
            edge = (
                not inside(sx - 1, sy)
                or not inside(sx + 1, sy)
                or not inside(sx, sy - 1)
                or not inside(sx, sy + 1)
            )
            if edge:
                pixels[x, y] = EDGE
                continue

            pixels[x, y] = FILL

    return image


def draw_panel(scale: float = 2.0) -> Image.Image:
    pad, gap = 9, 4
    plot_w, plot_h = 288, 144
    title_h, text_h, small_h = 18, 20, 18

    title_font = font(int(12.5 * scale), bold=True)
    text_font = font(int(11.5 * scale))
    small_font = font(int(10 * scale))

    probe = ImageDraw.Draw(Image.new("RGBA", (8, 8)))

    def width_of(text, fnt):
        return probe.textlength(text, font=fnt)

    title = "TURRET COVERAGE"
    count = "2 turrets (union)"
    weapon = "AH-99 Tarantula  \u00b7  30 mm turret"
    target = "AIMPOINT 2.4 km  IN ARC"

    content_w = max(
        plot_w * scale,
        width_of(title, title_font) + width_of(count, small_font) + 16 * scale,
        width_of(weapon, text_font),
        width_of(target, small_font),
    )
    width = int(content_w + pad * 2 * scale)
    height = int((pad + title_h + gap + plot_h + gap + text_h + small_h + 8) * scale)

    panel = Image.new("RGBA", (width, height), PANEL_BG)
    draw = ImageDraw.Draw(panel)

    draw.rectangle([0, 0, width - 1, height - 1], outline=(90, 160, 180, 110), width=max(1, int(scale)))

    x = pad * scale
    y = pad * 0.55 * scale

    draw.text((x, y), title, font=title_font, fill=ACCENT)
    draw.text((width - x - width_of(count, small_font), y + 1.5 * scale), count, font=small_font,
              fill=(190, 226, 236))

    rule_y = (pad * 0.55 + title_h + 1) * scale
    draw.line([x, rule_y, width - x, rule_y], fill=(90, 160, 180, 140), width=max(1, int(scale * 0.8)))

    mask = load_mask()
    plot = plot_image(mask, (int(plot_w * scale), int(plot_h * scale)))
    plot_x, plot_y = int(x), int((pad * 0.55 + title_h + gap) * scale)
    panel.alpha_composite(plot, (plot_x, plot_y))
    draw.rectangle(
        [plot_x, plot_y, plot_x + plot.width - 1, plot_y + plot.height - 1],
        outline=(70, 120, 140, 110),
        width=max(1, int(scale * 0.8)),
    )

    # Reference grid at 45 degrees across the whole plot, plus the nose axes (0/0).
    def plot_x_for(az: float) -> float:
        return plot_x + (az + 180) / 360 * plot.width

    def plot_y_for(el: float) -> float:
        return plot_y + (90 - el) / 180 * plot.height

    for az in (-135, -90, -45, 45, 90, 135):
        px = plot_x_for(az)
        draw.line([px, plot_y, px, plot_y + plot.height], fill=(66, 140, 82, 110), width=1)
    for el in (-45, 45):
        py = plot_y_for(el)
        draw.line([plot_x, py, plot_x + plot.width, py], fill=(66, 140, 82, 110), width=1)
    draw.line([plot_x_for(0), plot_y, plot_x_for(0), plot_y + plot.height], fill=(90, 190, 110, 150), width=1)
    draw.line([plot_x, plot_y_for(0), plot_x + plot.width, plot_y_for(0)], fill=(90, 190, 110, 150), width=1)

    # Nose marker at azimuth 0 / elevation 0.
    nose_x, nose_y = plot_x_for(0), plot_y_for(0)
    nose_r = 5 * scale
    draw.line(
        [(nose_x, nose_y - nose_r), (nose_x + nose_r, nose_y), (nose_x, nose_y + nose_r),
         (nose_x - nose_r, nose_y), (nose_x, nose_y - nose_r)],
        fill=(140, 255, 168, 240),
        width=max(1, int(scale)),
    )
    draw.text((nose_x + nose_r + 4, nose_y - small_font.size * 0.6), "NOSE", font=small_font,
              fill=(140, 255, 168, 240))

    # Markers: current aim (white cross) and target (accent square).
    def marker_position(az: float, el: float) -> tuple[float, float]:
        return (
            plot_x + max(3, min(plot.width - 3, (az + 180) / 360 * plot.width)),
            plot_y + max(3, min(plot.height - 3, (90 - el) / 180 * plot.height)),
        )

    def cross(draw_: ImageDraw.ImageDraw, centre: tuple[float, float], size: float, color, thickness: int = 2):
        cx, cy = centre
        draw_.line([cx - size, cy, cx + size, cy], fill=color, width=thickness)
        draw_.line([cx, cy - size, cx, cy + size], fill=color, width=thickness)

    def square(draw_: ImageDraw.ImageDraw, centre: tuple[float, float], size: float, color, thickness: int = 2):
        cx, cy = centre
        draw_.rectangle([cx - size, cy - size, cx + size, cy + size], outline=color, width=thickness)

    cross(draw, marker_position(38, 2), 7 * scale, (255, 255, 255, 235), max(1, int(scale)))
    square(draw, marker_position(104, 24), 4.5 * scale, (150, 245, 255, 240), max(1, int(scale)))

    y = (pad * 0.55 + title_h + gap + plot_h + gap) * scale
    lines = [
        (weapon, text_font, text_h, (188, 232, 198)),
        (target, small_font, small_h, (140, 255, 170)),
    ]
    for text, fnt, box_h, color in lines:
        draw.text((x, y + (box_h * scale - fnt.size) * 0.35), text, font=fnt, fill=color)
        y += box_h * scale

    return panel


def compose_panel() -> Image.Image:
    canvas = Image.new("RGB", (720, 700), BG)
    draw = ImageDraw.Draw(canvas)

    # Very simple "game view" backdrop: sky, haze, ground.
    for row in range(700):
        t = row / 700
        if t < 0.55:
            color = (int(18 + 26 * t), int(34 + 30 * t), int(48 + 34 * t))
        else:
            color = (int(28 + 18 * (1 - t)), int(38 + 20 * (1 - t)), int(30 + 14 * (1 - t)))
        draw.line([0, row, 720, row], fill=color)

    draw.text((30, 20), "Nuclear Option  \u00b7  Gimbal Display 0.0.1(10)", font=font(20), fill=(120, 150, 160))
    draw.text((30, 48), "HUD panel, centred at PanelCenterX/Y = 0.12 / 0.16", font=font(17), fill=(96, 128, 140))

    panel = draw_panel()
    canvas.paste(panel, (30, 700 - 24 - panel.height), panel)

    return canvas


# ------------------------------------------------------------------ HUD preview


def load_hud_lines() -> list[tuple[str, list[tuple[float, float, float]]]]:
    groups: list[tuple[str, list[tuple[float, float, float]]]] = []
    current: list[tuple[float, float, float]] = []
    role = "union"
    with open(PREVIEW / "dome.csv", newline="", encoding="ascii") as handle:
        for line in handle:
            line = line.strip()
            if not line or line.startswith("#"):
                if current:
                    groups.append((role, current))
                    current = []
                continue
            role, x, y, z = line.split(";")
            x, y, z = float(x), float(y), float(z)
            current.append((x, y, z))
    if current:
        groups.append((role, current))
    return groups


def project(point, yaw, pitch, distance, scale, centre):
    x, y, z = point
    cy, sy = math.cos(yaw), math.sin(yaw)
    x, z = x * cy - z * sy, x * sy + z * cy
    cp, sp = math.cos(pitch), math.sin(pitch)
    y, z = y * cp - z * sp, y * sp + z * cp
    depth = z + distance
    if depth <= 0.1:
        return None
    factor = scale / depth
    return (centre[0] + x * factor, centre[1] - y * factor)


def compose_hud_projection() -> Image.Image:
    """Mock of the 'at infinity' HUD projection: directions only, no parallax."""
    width, height = 1240, 700
    canvas = Image.new("RGB", (width, height), BG)
    draw = ImageDraw.Draw(canvas)

    horizon = int(height * 0.52)
    for row in range(height):
        if row < horizon:
            t = row / max(1, horizon)
            color = (int(10 + 26 * t), int(24 + 40 * t), int(38 + 52 * t))
        else:
            t = (row - horizon) / max(1, height - horizon)
            color = (int(30 + 10 * (1 - t)), int(38 + 10 * (1 - t)), int(30 + 6 * (1 - t)))
        draw.line([0, row, width, row], fill=color)
    draw.line([0, horizon, width, horizon], fill=(70, 96, 108), width=2)

    yaw = math.radians(0.0)
    pitch = math.radians(10.0)
    fov_y = 72.0
    tan_half = math.tan(math.radians(fov_y * 0.5))
    aspect = width / height

    forward = (math.sin(yaw) * math.cos(pitch), math.sin(pitch), math.cos(yaw) * math.cos(pitch))
    right = (math.cos(yaw), 0.0, -math.sin(yaw))
    up = (
        forward[1] * right[2] - forward[2] * right[1],
        forward[2] * right[0] - forward[0] * right[2],
        forward[0] * right[1] - forward[1] * right[0],
    )

    def dot(a, b):
        return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]

    def project(point):
        length = math.sqrt(sum(value * value for value in point)) or 1.0
        direction = (point[0] / length, point[1] / length, point[2] / length)
        z = dot(direction, forward)
        if z <= 0.06:
            return None
        ndc_x = (dot(direction, right) / z) / (tan_half * aspect)
        ndc_y = (dot(direction, up) / z) / tan_half
        return ((ndc_x * 0.5 + 0.5) * width, (1 - (ndc_y * 0.5 + 0.5)) * height)

    for role, polyline in load_hud_lines():
        points = [project(point) for point in polyline]
        points = [point for point in points if point]
        if len(points) <= 1:
            continue
        if role == "inner":
            draw.line(points, fill=(120, 255, 150, 220), width=1, joint="curve")
        else:
            draw.line(points, fill=(92, 255, 122), width=3, joint="curve")

    # Centre reference and roll horizon ticks.
    draw.line([width / 2 - 14, height / 2, width / 2 + 14, height / 2], fill=(220, 240, 245), width=2)
    draw.line([width / 2, height / 2 - 14, width / 2, height / 2 + 14], fill=(220, 240, 245), width=2)

    # Caption plate so the wireframe does not cut through the text.
    plate = Image.new("RGB", (760, 104), (6, 12, 16))
    canvas.paste(plate, (24, 20))
    draw.rectangle([24, 20, 24 + 759, 20 + 103], outline=(40, 62, 70))
    draw.text((40, 32), "Nuclear Option  \u00b7  Gimbal Display 0.0.1(10)", font=font(22),
              fill=(120, 150, 160))
    draw.text((40, 64), "HUD overlay: thick green silhouette with a thin inset edge, no fill or grid.\n"
                        "Projected at infinity, so it does not move with the airframe's position.",
              font=font(19), fill=(140, 172, 182), spacing=6)
    return canvas


def main() -> None:
    compose_panel().save(DOCS / "panel-preview.png")
    compose_hud_projection().save(DOCS / "hud-preview.png")
    print("wrote", DOCS / "panel-preview.png")
    print("wrote", DOCS / "hud-preview.png")


if __name__ == "__main__":
    main()

