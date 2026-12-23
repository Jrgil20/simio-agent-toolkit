#!/usr/bin/env python3
"""Renderiza demo/transcript.txt como GIF animado de terminal (requiere Pillow).

Uso:
    python demo/render_gif.py [--transcript demo/transcript.txt]
                              [--out docs/demo.gif] [--poster docs/demo-poster.png]

Pensado para Windows (Consolas); en Linux usa DejaVu Sans Mono como fallback.
"""
from __future__ import annotations

import argparse
import math
import os
import sys

try:
    from PIL import Image, ImageDraw, ImageFont
except ImportError:  # pragma: no cover
    sys.exit("Falta Pillow. Instala con: python -m pip install pillow")

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PAGE_MARKER = "::page"

# ---------------------------------------------------------------- paleta (GitHub dark)
BG = (13, 17, 23)
BAR = (22, 27, 34)
BORDER = (48, 54, 61)
WHITE = (240, 246, 252)
TEXT = (201, 209, 217)
MUTED = (139, 148, 158)
DIM = (110, 118, 129)
GREEN = (63, 185, 80)
BRIGHT_GREEN = (126, 231, 135)
BLUE = (121, 192, 255)
CYAN = (86, 212, 221)
YELLOW = (227, 179, 65)
PURPLE = (210, 168, 255)
CURSOR = (126, 231, 135)

WIDTH = 1240
TOP_H = 38
BOTTOM_H = 28
PAD_LEFT = 28
PAD_RIGHT = 28
PAD_TOP = 18
PAD_BOTTOM = 14
LINE_H = 23
FONT_SIZE = 15

DEFAULT_TITLES = [
    "SimioProbe · inspección CLI",
    "SimioMcp · initialize + tools",
    "SimioMcp · set_properties",
    "SimioMcp · run_experiment + CSV",
]


def load_font(size: int, bold: bool = False):
    if os.name == "nt":
        candidates = (
            [r"C:\Windows\Fonts\consolab.ttf", r"C:\Windows\Fonts\consola.ttf"]
            if bold
            else [r"C:\Windows\Fonts\consola.ttf"]
        )
    else:
        base = "/usr/share/fonts/truetype/dejavu/"
        candidates = [base + ("DejaVuSansMono-Bold.ttf" if bold else "DejaVuSansMono.ttf")]
    for path in candidates:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def read_pages(path: str):
    with open(path, "r", encoding="utf-8") as fh:
        raw = fh.read().replace("\r\n", "\n").replace("\r", "\n").split("\n")
    pages = [[]]
    for line in raw:
        if line.strip() == PAGE_MARKER:
            pages.append([])
        elif line.strip():
            pages[-1].append(line.rstrip())
    return [page for page in pages if page]


def styled_segments(line: str):
    """Convierte una linea en segmentos (texto, color, bold)."""
    if line.startswith("$ "):
        return [("$ ", BRIGHT_GREEN, True), (line[2:], WHITE, True)]
    if line.startswith("# "):
        return [(line, DIM, False)]
    if line.startswith("→ "):
        return [("→ ", CYAN, True), (line[2:], TEXT, False)]
    if line.startswith("← "):
        body = line[2:]
        color = BRIGHT_GREEN if body.startswith("OK   ") else WHITE
        return [("← ", BRIGHT_GREEN, True), (body, color, False)]
    if line.startswith("OK   "):
        return [(line, BRIGHT_GREEN, True)]
    if line.strip() == "...":
        return [(line, DIM, False)]
    if line.startswith("Scenario;"):
        return [(line, BLUE, False)]
    if line.startswith("Scenario1;") or line.startswith("Scenario2;"):
        return [(line, YELLOW, False)]
    if "TODOS CARGAN SIN ERRORES" in line:
        return [(line, BRIGHT_GREEN, True)]
    return [(line, TEXT, False)]


def build_rows(segments, max_cols: int, break_at_comma: bool = False):
    flat = [(ch, color, bold) for text, color, bold in segments for ch in text]
    rows = []
    index = 0
    while True:
        prefix = [] if not rows else [("  ", DIM, False)]
        available = max_cols - (0 if not rows else 2)
        end = min(len(flat), index + available)
        if break_at_comma and end < len(flat):
            # Preferir cortar despues de una coma (JSON-RPC) antes que a mitad de una palabra.
            lower = index + max(20, available // 2)
            cut = -1
            for k in range(end - 1, lower - 1, -1):
                if flat[k][0] == ",":
                    cut = k + 1
                    break
            if cut > index:
                end = cut
        chunk = flat[index:end]
        rows.append((prefix, chunk))
        index = end
        if index >= len(flat):
            break
    return rows


class Renderer:
    def __init__(self, pages_lines):
        self.font = load_font(FONT_SIZE, False)
        self.font_bold = load_font(FONT_SIZE, True)
        self.title_font = load_font(13, True)
        self.title_font_regular = load_font(12, False)
        self.status_font = load_font(12, False)
        self.char_w = self.font.getlength("0")
        self.max_cols = int((WIDTH - PAD_LEFT - PAD_RIGHT) / self.char_w)

        self.pages = []
        max_rows = 1
        for page_lines in pages_lines:
            items = []
            for line in page_lines:
                rows = build_rows(styled_segments(line), self.max_cols, break_at_comma=line.startswith("→ "))
                typed = line.startswith("$ ") or line.startswith("→ ")
                total_chars = sum(len(row) for _, row in rows)
                items.append({"raw": line, "rows": rows, "typed": typed, "total_chars": total_chars})
            self.pages.append(items)
            max_rows = max(max_rows, sum(len(item["rows"]) for item in items))

        self.height = TOP_H + PAD_TOP + max_rows * LINE_H + PAD_BOTTOM + BOTTOM_H

    # -------------------------------------------------------------- dibujo
    def draw_chrome(self, draw: ImageDraw.ImageDraw, page_index: int, page_count: int):
        h = self.height
        draw.rectangle((0, 0, WIDTH - 1, TOP_H), fill=BAR)
        draw.line((0, TOP_H, WIDTH - 1, TOP_H), fill=BORDER, width=1)

        dots = [(20, (248, 81, 73)), (38, (227, 179, 65)), (56, (63, 185, 80))]
        for cx, color in dots:
            draw.ellipse((cx - 5, TOP_H // 2 - 5, cx + 5, TOP_H // 2 + 5), fill=color)

        title = "simio-agent-toolkit · demo de uso"
        tx = 76
        draw.text((tx, 11), title, font=self.title_font, fill=WHITE)
        badge = "SimioAPI stub · sin Simio"
        badge_x = int(tx + self.title_font.getlength(title) + 16)
        badge_w = int(self.title_font_regular.getlength(badge) + 16)
        draw.rounded_rectangle(
            (badge_x, 9, badge_x + badge_w, TOP_H - 9),
            radius=9,
            fill=(38, 32, 16),
            outline=(120, 95, 25),
            width=1,
        )
        draw.text((badge_x + 8, 14), badge, font=self.title_font_regular, fill=YELLOW)

        url = "github.com/Jrgil20/simio-agent-toolkit"
        url_w = self.title_font_regular.getlength(url)
        draw.text((WIDTH - 20 - url_w, 14), url, font=self.title_font_regular, fill=DIM)

        y0 = h - BOTTOM_H
        draw.rectangle((0, y0, WIDTH - 1, h - 1), fill=BAR)
        draw.line((0, y0, WIDTH - 1, y0), fill=BORDER, width=1)
        titles = DEFAULT_TITLES if page_count == len(DEFAULT_TITLES) else []
        label = titles[page_index] if titles else "Demo"
        left = "Página {0}/{1} · {2}".format(page_index + 1, page_count, label)
        draw.text((20, y0 + 7), left, font=self.status_font, fill=MUTED)
        right = "JSON-RPC 2.0 · stdio · UTF-8"
        rw = self.status_font.getlength(right)
        draw.text((WIDTH - 20 - rw, y0 + 7), right, font=self.status_font, fill=DIM)

    def draw_item(self, draw, item, progress, y, show_cursor):
        full = progress == -1
        remaining = 10 ** 9 if full else progress
        for row_index, (prefix, chunk) in enumerate(item["rows"]):
            row_y = y + row_index * LINE_H
            x = PAD_LEFT
            if row_index > 0:
                for text, color, bold in prefix:
                    draw.text((x, row_y), text, font=self.font, fill=color)
                    x += self.font.getlength(text)
            if not full and remaining <= 0:
                break
            take = len(chunk) if full else min(len(chunk), remaining)
            i = 0
            while i < take:
                color = chunk[i][1]
                bold = chunk[i][2]
                chars = []
                j = i
                while j < take and chunk[j][1] == color and chunk[j][2] == bold:
                    chars.append(chunk[j][0])
                    j += 1
                text = "".join(chars)
                font = self.font_bold if bold else self.font
                draw.text((x, row_y), text, font=font, fill=color)
                x += font.getlength(text)
                i = j
            if not full:
                remaining -= take
                if remaining <= 0:
                    if show_cursor:
                        draw.rectangle((x + 1, row_y + 2, x + 8, row_y + FONT_SIZE + 3), fill=CURSOR)
                    break

    def render(self, page_index: int, progress, cursor_index=-1, page_count=None):
        page_count = page_count or len(self.pages)
        img = Image.new("RGB", (WIDTH, self.height), BG)
        draw = ImageDraw.Draw(img)
        self.draw_chrome(draw, page_index, page_count)

        y = TOP_H + PAD_TOP
        for index, item in enumerate(self.pages[page_index]):
            value = progress[index]
            if value != 0:
                self.draw_item(draw, item, value, y, show_cursor=(index == cursor_index))
            y += len(item["rows"]) * LINE_H
        return img

    def render_full(self, page_index: int):
        progress = [-1] * len(self.pages[page_index])
        return self.render(page_index, progress)


def build_palette_source(renderer: Renderer):
    """Montaje con todas las paginas completas para derivar una paleta global estable."""
    pages = len(renderer.pages)
    montage = Image.new("RGB", (WIDTH * pages, renderer.height), BG)
    for page_index in range(pages):
        montage.paste(renderer.render_full(page_index), (page_index * WIDTH, 0))
    return montage.quantize(colors=64, method=Image.Quantize.MEDIANCUT)


def render_gif(renderer: Renderer, out_path: str):
    palette_img = build_palette_source(renderer)
    frames = []
    durations = []

    def emit(rgb_img, duration_ms):
        frames.append(rgb_img.quantize(palette=palette_img, dither=Image.Dither.NONE))
        durations.append(int(duration_ms))

    page_count = len(renderer.pages)
    for page_index, items in enumerate(renderer.pages):
        progress = [0] * len(items)

        blank_duration = 150 if page_index == 0 else 220
        emit(renderer.render(page_index, progress), blank_duration)

        for item_index, item in enumerate(items):
            if item["typed"]:
                total = item["total_chars"]
                steps = max(4, min(16, int(math.ceil(total / 4.0))))
                for step in range(1, steps + 1):
                    revealed = int(round(total * step / steps))
                    if step == steps:
                        progress[item_index] = -1
                        emit(renderer.render(page_index, progress), 110)
                    else:
                        progress[item_index] = revealed
                        emit(renderer.render(page_index, progress, cursor_index=item_index), 42)
            else:
                progress[item_index] = -1
                pause = 110 if item["raw"].startswith("# ") else 65
                emit(renderer.render(page_index, progress), pause)

        hold = 2600 if page_index == page_count - 1 else 1900
        emit(renderer.render(page_index, progress), hold)

    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    first = frames[0]
    first.save(
        out_path,
        save_all=True,
        append_images=frames[1:],
        duration=durations,
        loop=0,
        optimize=True,
        disposal=1,
    )
    return len(frames), sum(durations) / 1000.0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--transcript", default=os.path.join(REPO_ROOT, "demo", "transcript.txt"))
    parser.add_argument("--out", default=os.path.join(REPO_ROOT, "docs", "demo.gif"))
    parser.add_argument("--poster", default=os.path.join(REPO_ROOT, "docs", "demo-poster.png"))
    args = parser.parse_args()

    pages = read_pages(args.transcript)
    if not pages:
        print("La transcripcion esta vacia: " + args.transcript, file=sys.stderr)
        return 2

    renderer = Renderer(pages)
    frame_count, seconds = render_gif(renderer, args.out)

    if args.poster:
        os.makedirs(os.path.dirname(os.path.abspath(args.poster)), exist_ok=True)
        renderer.render_full(0).save(args.poster, optimize=True)

    size_kb = os.path.getsize(args.out) / 1024.0
    print("GIF escrito: {0} ({1} frames, {2:.1f} s, {3:.0f} KB, {4}x{5})".format(
        os.path.relpath(os.path.abspath(args.out), REPO_ROOT), frame_count, seconds, size_kb,
        WIDTH, renderer.height))
    if args.poster:
        print("Poster escrito: " + os.path.relpath(os.path.abspath(args.poster), REPO_ROOT))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
