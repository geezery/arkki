# Image test files

Made by `python3 tools/make_image_fixtures.py tests/Arkki.Tests/Data/Images` (Pillow and ffmpeg), so the
image loader is tested against what other producers write.

| Files | Made with | What they exercise |
|---|---|---|
| `rgb.png`, `rgba.png`, `gray.png`, `palette.png`, `mono.png` | Pillow | the plain image each interlaced file must equal: 13 × 11 pixels, so every pass has a ragged edge |
| `*-interlaced.png` | ffmpeg (`-flags +ildct`) from the plain files | Adam7 interlacing in each colour type |
| `rgb16.png`, `rgb16-interlaced.png` | ffmpeg (`rgb48be`) | 16-bit samples, plain and interlaced |
| `orientation-1.jpg` … `orientation-8.jpg` | Pillow | one picture (red, green, blue and yellow quarters, 32 × 16) stored turned and mirrored the eight ways EXIF orientation names |
