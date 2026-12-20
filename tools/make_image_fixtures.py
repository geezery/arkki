"""Makes the files under tests/Arkki.Tests/Data/Images. Needs Pillow and ffmpeg.

    python3 tools/make_image_fixtures.py tests/Arkki.Tests/Data/Images
"""
import sys, subprocess, os
from PIL import Image, ImageOps
out = sys.argv[1]
# --- PNG sources: 13 x 11, so every Adam7 pass has a ragged edge
W, H = 13, 11
def px(x, y): return ((x * 37 + y * 11) % 256, (x * 5 + y * 53) % 256, (x * y * 7) % 256)
rgb = Image.new("RGB", (W, H)); rgb.putdata([px(x, y) for y in range(H) for x in range(W)])
rgba = rgb.copy(); rgba.putalpha(Image.frombytes("L", (W, H), bytes((x * 19 + y * 3) % 256 for y in range(H) for x in range(W))))
variants = {
    "rgb": (rgb, "rgb24"), "rgba": (rgba, "rgba"), "gray": (rgb.convert("L"), "gray"),
    "palette": (rgb.quantize(16), "pal8"), "mono": (rgb.convert("1"), "monob"), "rgb16": (rgb, "rgb48be"),
}
for name, (im, fmt) in variants.items():
    plain = os.path.join(out, f"{name}.png")
    im.save(plain)
    inter = os.path.join(out, f"{name}-interlaced.png")
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", plain, "-pix_fmt", fmt, "-flags", "+ildct", "-frames:v", "1", "-update", "1", inter], check=True)
    b = Image.open(inter)
    assert b.info.get("interlace") == 1, (name, b.info)
    if name == "rgb16":
        # Pillow reads 16-bit colour its own way, so the plain file to compare with comes from ffmpeg too.
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", plain, "-pix_fmt", fmt, "-frames:v", "1", "-update", "1", plain + ".tmp.png"], check=True)
        os.replace(plain + ".tmp.png", plain)
        assert Image.open(plain).info.get("interlace") != 1
    else:
        assert Image.open(plain).convert("RGBA").tobytes() == b.convert("RGBA").tobytes(), name
    print(name, b.mode, os.path.getsize(inter))
# --- JPEG: an upright picture of four coloured quarters, stored turned eight ways
up = Image.new("RGB", (32, 16))
for (x0, y0, c) in [(0, 0, (230, 20, 20)), (16, 0, (20, 200, 20)), (0, 8, (20, 20, 230)), (16, 8, (240, 220, 20))]:
    up.paste(c, (x0, y0, x0 + 16, y0 + 8))
T = Image.Transpose
inverse = {1: None, 2: T.FLIP_LEFT_RIGHT, 3: T.ROTATE_180, 4: T.FLIP_TOP_BOTTOM, 5: T.TRANSPOSE, 6: T.ROTATE_90, 7: T.TRANSVERSE, 8: T.ROTATE_270}
for k, t in inverse.items():
    stored = up if t is None else up.transpose(t)
    exif = Image.Exif(); exif[0x0112] = k
    p = os.path.join(out, f"orientation-{k}.jpg")
    stored.save(p, quality=95, subsampling=0, exif=exif)
    back = ImageOps.exif_transpose(Image.open(p))
    assert back.size == (32, 16), (k, back.size)
    for (x, y, c) in [(4, 4, (230, 20, 20)), (28, 4, (20, 200, 20)), (4, 12, (20, 20, 230)), (28, 12, (240, 220, 20))]:
        got = back.getpixel((x, y)); assert all(abs(g - e) < 12 for g, e in zip(got, c)), (k, got, c)
    print("jpeg", k, stored.size, os.path.getsize(p))
