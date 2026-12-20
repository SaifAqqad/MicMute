#!/usr/bin/env python3
"""
Builds MicMute's app icon from code: an SVG master, PNGs for every size, a Windows .ico, the Microsoft
Store package's logos and a macOS .icns.
Needs ImageMagick with librsvg (`magick`) and Pillow.

    python3 packaging/icon/make_icon.py [--preview DIR] [--palette NAME]
"""
import argparse
import io
import math
import struct
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]

PALETTES = {
    # top-left, bottom-right of the plate
    "orange": ("#FF9A5A", "#F04A1D"),  # around the app's accent (MicMute 1.x's orange, #FF572D)
    "indigo": ("#7B7CFF", "#4B2FD6"),
    "ocean": ("#38BDF8", "#4F46E5"),
    "coral": ("#FF8A65", "#E1306C"),
    "graphite": ("#4A4E5A", "#1C1E24"),
}


def squircle(size: float, inset: float = 0.0, n: float = 5.0, steps: int = 720) -> str:
    """Superellipse path (the continuous-corner 'squircle' modern icon plates use)."""
    c = size / 2
    r = c - inset
    pts = []
    for i in range(steps):
        t = 2 * math.pi * i / steps
        ct, st = math.cos(t), math.sin(t)
        x = c + r * math.copysign(abs(ct) ** (2 / n), ct)
        y = c + r * math.copysign(abs(st) ** (2 / n), st)
        pts.append(f"{x:.2f},{y:.2f}")
    return "M" + " L".join(pts) + " Z"


def mic_glyph(stroke: float, slash: bool, bg_mask_id: str | None, detail: str = "plain") -> str:
    """White microphone centred on a 1024 canvas. Optional mute slash, cut out of the mic with a gap."""
    body = '<rect x="402" y="222" width="220" height="340" rx="110" fill="url(#glyph)"/>'
    cradle = f'<path d="M352 470 v18 a160 160 0 0 0 320 0 v-18" fill="none" stroke="url(#glyph)" stroke-width="{stroke}" stroke-linecap="round"/>'
    stem = f'<path d="M512 648 V770" stroke="url(#glyph)" stroke-width="{stroke}" stroke-linecap="round"/>'
    base = f'<path d="M422 778 H602" stroke="url(#glyph)" stroke-width="{stroke}" stroke-linecap="round"/>'
    mic = body + cradle + stem + base
    if detail == "grille":
        mic += "".join(f'<rect x="452" y="{y}" width="120" height="22" rx="11" fill="url(#plate)" opacity="0.55"/>' for y in (300, 346, 392))
    elif detail == "split":
        mic = mic.replace('<rect x="402" y="222" width="220" height="340" rx="110" fill="url(#glyph)"/>',
            '<clipPath id="half"><rect x="512" y="0" width="512" height="1024"/></clipPath>'
            '<rect x="402" y="222" width="220" height="340" rx="110" fill="url(#glyph)"/>'
            '<rect x="402" y="222" width="220" height="340" rx="110" fill="url(#plate)" opacity="0.45" clip-path="url(#half)"/>')
    elif detail == "waves":
        w = stroke * 0.62
        for r, o in ((250, 0.85), (330, 0.45)):
            for side in (-1, 1):
                a0, a1 = math.radians(-28), math.radians(28)
                cx, cy = 512, 392
                x0, y0 = cx + side * r * math.cos(a0), cy + r * math.sin(a0)
                x1, y1 = cx + side * r * math.cos(a1), cy + r * math.sin(a1)
                sweep = 1 if side == 1 else 0
                mic += f'<path d="M{x0:.1f} {y0:.1f} A{r} {r} 0 0 {sweep} {x1:.1f} {y1:.1f}" fill="none" stroke="#fff" stroke-opacity="{o}" stroke-width="{w:.0f}" stroke-linecap="round"/>'
    if not slash:
        return mic
    x1, y1, x2, y2 = 318, 262, 706, 778
    gap = stroke * 0.55
    mask = (
        f'<mask id="{bg_mask_id}" maskUnits="userSpaceOnUse" x="0" y="0" width="1024" height="1024">'
        f'<rect width="1024" height="1024" fill="#fff"/>'
        f'<path d="M{x1} {y1} L{x2} {y2}" stroke="#000" stroke-width="{stroke + 2 * gap}" stroke-linecap="round"/>'
        "</mask>"
    )
    line = f'<path d="M{x1} {y1} L{x2} {y2}" stroke="url(#glyph)" stroke-width="{stroke}" stroke-linecap="round"/>'
    return f"<defs>{mask}</defs><g mask=\"url(#{bg_mask_id})\">{mic}</g>{line}"


def svg(palette: str, slash: bool, small: bool = False, mac: bool = False, detail: str = "plain") -> str:
    top, bottom = PALETTES[palette]
    stroke = 84 if small else 56
    plate = squircle(1024, inset=0 if not mac else 0)
    shadow = "" if small else 'filter="url(#lift)"'
    # Fill more of the plate at tiny sizes so the mic stays readable.
    glyph_scale = ' transform="translate(512 500) scale(1.14) translate(-512 -500)"' if small else ""
    glyph = mic_glyph(stroke, slash, "cut", "plain" if small and detail == "grille" else detail)
    if small:
        # Bolder body at tiny sizes.
        glyph = glyph.replace('x="402" y="222" width="220"', 'x="387" y="206" width="250"').replace('rx="110"', 'rx="125"')
    content = f"""
  <defs>
    <linearGradient id="plate" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="{top}"/>
      <stop offset="1" stop-color="{bottom}"/>
    </linearGradient>
    <linearGradient id="sheen" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#fff" stop-opacity="0.22"/>
      <stop offset="0.5" stop-color="#fff" stop-opacity="0"/>
    </linearGradient>
    <linearGradient id="glyph" gradientUnits="userSpaceOnUse" x1="0" y1="200" x2="0" y2="800">
      <stop offset="0" stop-color="#FFFFFF"/>
      <stop offset="1" stop-color="#ECEBFF"/>
    </linearGradient>
    <filter id="lift" x="-20%" y="-20%" width="140%" height="140%">
      <feDropShadow dx="0" dy="14" stdDeviation="20" flood-color="#10063A" flood-opacity="0.28"/>
    </filter>
  </defs>
  <path d="{plate}" fill="url(#plate)"/>
  <path d="{plate}" fill="url(#sheen)"/>
  <path d="{plate}" fill="none" stroke="#fff" stroke-opacity="0.18" stroke-width="6"/>
  <g {shadow}{glyph_scale}>{glyph}</g>"""
    if mac:
        # macOS icon grid: 824px plate centred in 1024 with a soft shadow below it.
        content = f"""
  <defs>
    <filter id="drop" x="-20%" y="-20%" width="140%" height="140%">
      <feDropShadow dx="0" dy="10" stdDeviation="14" flood-color="#000" flood-opacity="0.30"/>
    </filter>
  </defs>
  <g transform="translate(100 100) scale({824 / 1024})" filter="url(#drop)">{content}</g>"""
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024">{content}\n</svg>\n'


def render(svg_text: str, size: int) -> Image.Image:
    png = subprocess.run(
        ["magick", "-background", "none", "svg:-", "-resize", f"{size}x{size}", "png:-"],
        input=svg_text.encode(), capture_output=True, check=True,
    ).stdout
    return Image.open(io.BytesIO(png)).convert("RGBA")


def write_icns(path: Path, images: dict[int, Image.Image]) -> None:
    """macOS .icns with PNG-encoded entries."""
    types = {16: b"icp4", 32: b"icp5", 64: b"icp6", 128: b"ic07", 256: b"ic08", 512: b"ic09", 1024: b"ic10"}
    chunks = b""
    for size, kind in types.items():
        buf = io.BytesIO()
        images[size].save(buf, "PNG", optimize=True)
        data = buf.getvalue()
        chunks += kind + struct.pack(">I", len(data) + 8) + data
    path.write_bytes(b"icns" + struct.pack(">I", len(chunks) + 8) + chunks)


def write_ico(path: Path, images: dict[int, Image.Image]) -> None:
    """
    Windows .ico the way the shell expects it: 32-bit DIB frames below 256 px, PNG at 256, and
    planes = 1. Pillow writes every frame as PNG with planes = 0; Windows weighs planes x bit count
    when it picks a frame from an exe, so that can make it scale up a small frame (a blurry Start
    menu and taskbar icon).
    """
    entries = []
    for size, image in sorted(images.items()):
        image = image.convert("RGBA")
        if size >= 256:
            buf = io.BytesIO()
            image.save(buf, "PNG", optimize=True)
            data = buf.getvalue()
        else:
            pixels = image.tobytes("raw", "BGRA")
            stride = size * 4
            xor = b"".join(pixels[y * stride:(y + 1) * stride] for y in reversed(range(size)))  # bottom-up
            mask_stride = ((size + 31) // 32) * 4
            alpha = image.getchannel("A").tobytes()
            rows = []
            for y in reversed(range(size)):
                row = bytearray(mask_stride)
                for x in range(size):
                    if alpha[y * size + x] == 0:
                        row[x // 8] |= 0x80 >> (x % 8)
                rows.append(bytes(row))
            mask = b"".join(rows)
            header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, len(xor) + len(mask), 0, 0, 0, 0)
            data = header + xor + mask
        entries.append((size, data))

    offset = 6 + 16 * len(entries)
    directory = struct.pack("<HHH", 0, 1, len(entries))
    blobs = b""
    for size, data in entries:
        dim = 0 if size >= 256 else size
        directory += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
        blobs += data
    path.write_bytes(directory + blobs)


def write_msix_assets(folder: Path, at) -> None:
    """
    The Store package's logos, named with the scale and target-size qualifiers that resources.pri
    picks from. The icon brings its own plate, so the "unplated" taskbar variants are the same image.
    """
    folder.mkdir(parents=True, exist_ok=True)

    def centred(width: int, height: int, icon: int) -> Image.Image:
        canvas = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        canvas.alpha_composite(at(icon), ((width - icon) // 2, (height - icon) // 2))
        return canvas

    for scale in [100, 125, 150, 200, 400]:
        at(44 * scale // 100).save(folder / f"Square44x44Logo.scale-{scale}.png", optimize=True)
    for size in [16, 24, 32, 48, 256]:
        image = at(size)
        for form in ["", "_altform-unplated", "_altform-lightunplated"]:
            image.save(folder / f"Square44x44Logo.targetsize-{size}{form}.png", optimize=True)
    for scale in [100, 200, 400]:
        side = 150 * scale // 100
        centred(side, side, side * 3 // 5).save(folder / f"Square150x150Logo.scale-{scale}.png", optimize=True)
        at(50 * scale // 100).save(folder / f"StoreLogo.scale-{scale}.png", optimize=True)
    for scale in [100, 200]:
        width, height = 620 * scale // 100, 300 * scale // 100
        centred(width, height, height // 2).save(folder / f"SplashScreen.scale-{scale}.png", optimize=True)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--palette", default="orange", choices=PALETTES)
    parser.add_argument("--slash", action="store_true", help="draw the mute slash")
    parser.add_argument("--detail", default="split", choices=["plain", "grille", "split", "waves"])
    parser.add_argument("--preview", type=Path, help="only render a 512px preview into this folder")
    args = parser.parse_args()

    if args.preview:
        args.preview.mkdir(parents=True, exist_ok=True)
        name = f"{args.palette}-{args.detail}{'-slash' if args.slash else ''}"
        render(svg(args.palette, args.slash, detail=args.detail), 512).save(args.preview / f"{name}.png")
        render(svg(args.palette, args.slash, small=True, detail=args.detail), 32).save(args.preview / f"{name}-32.png")
        render(svg(args.palette, args.slash, mac=True, detail=args.detail), 512).save(args.preview / f"{name}-mac.png")
        return 0

    master, small, mac = (svg(args.palette, args.slash, detail=args.detail, **kw) for kw in ({}, {"small": True}, {"mac": True}))

    def at(size: int, source: str | None = None) -> Image.Image:
        return render(source or (small if size <= 32 else master), size)

    # Windows .ico (app, Velopack setup, settings window) and the in-app PNG.
    # Includes the 125%/150%/200% steps of the 16, 24, 32 and 48 px shell sizes so Windows downscales
    # as little as possible.
    ico_sizes = [16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 128, 256]
    frames = {s: at(s) for s in ico_sizes}
    write_ico(ROOT / "src/MicMute.App/Assets/micmute.ico", frames)
    at(256).save(ROOT / "src/MicMute.App/Assets/micmute.png", optimize=True)
    # Built-in copy: the Windows tray shows app.ico until the mic state is known.
    write_ico(ROOT / "src/MicMute.Core/Resources/Icons/app.ico", frames)

    # Linux: hicolor icon theme sizes + scalable SVG.
    linux = ROOT / "packaging/linux/icons"
    for s in [16, 24, 32, 48, 64, 128, 256, 512]:
        (linux / f"{s}x{s}/apps").mkdir(parents=True, exist_ok=True)
        at(s).save(linux / f"{s}x{s}/apps/io.github.SaifAqqad.MicMute.png", optimize=True)
    (linux / "scalable/apps").mkdir(parents=True, exist_ok=True)
    (linux / "scalable/apps/io.github.SaifAqqad.MicMute.svg").write_text(master)
    at(256).save(ROOT / "packaging/linux/io.github.SaifAqqad.MicMute.png", optimize=True)

    write_msix_assets(ROOT / "packaging/windows/msix/Assets", at)
    # The Store listing's "1:1 app tile icon", uploaded in Partner Center rather than packaged.
    (ROOT / "packaging/windows/msix/listing").mkdir(exist_ok=True)
    at(300).save(ROOT / "packaging/windows/msix/listing/app-tile-300.png", optimize=True)

    # macOS .icns on Apple's icon grid.
    write_icns(ROOT / "packaging/macos/MicMute.icns", {s: render(mac, s) for s in [16, 32, 64, 128, 256, 512, 1024]})
    print("Icons written")
    return 0


if __name__ == "__main__":
    sys.exit(main())
