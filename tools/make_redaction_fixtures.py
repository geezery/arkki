"""Makes the JPEG files the redaction tests blank: python3 tools/make_redaction_fixtures.py tests/Arkki.Tests/Data/Images

Each is a 96 x 64 picture with the word SECRET drawn across its middle on a gradient, so a blanked block shows and
every block around it has detail of its own. Pillow writes them as other producers do: chroma subsampling, restart
markers, a grey picture, and a progressive file that cannot be blanked in part.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw


def picture(mode: str) -> Image.Image:
    image = Image.new("RGB", (96, 64))
    pixels = image.load()
    for y in range(64):
        for x in range(96):
            pixels[x, y] = (x * 255 // 95, y * 255 // 63, (x + y) * 255 // 158)
    ImageDraw.Draw(image).text((20, 26), "SECRET", fill=(0, 0, 0))
    return image.convert(mode)


def main(folder: str) -> None:
    out = Path(folder)
    picture("RGB").save(out / "redact-420.jpg", quality=90, subsampling=2)
    picture("RGB").save(out / "redact-444-restart.jpg", quality=90, subsampling=0, restart_marker_blocks=3)
    picture("RGB").save(out / "redact-420-restart.jpg", quality=90, subsampling=2, restart_marker_rows=1)
    picture("L").save(out / "redact-gray.jpg", quality=90)
    picture("RGB").save(out / "redact-progressive.jpg", quality=90, progressive=True)


if __name__ == "__main__":
    main(sys.argv[1])
