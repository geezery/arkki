# Image test files

Made by `python3 tools/make_image_fixtures.py tests/Arkki.Tests/Data/Images` (Pillow and ffmpeg), so the
image loader is tested against what other producers write.

| Files | Made with | What they exercise |
|---|---|---|
| `rgb.png`, `rgba.png`, `gray.png`, `palette.png`, `mono.png` | Pillow | the plain image each interlaced file must equal: 13 × 11 pixels, so every pass has a ragged edge |
| `*-interlaced.png` | ffmpeg (`-flags +ildct`) from the plain files | Adam7 interlacing in each colour type |
| `rgb16.png`, `rgb16-interlaced.png` | ffmpeg (`rgb48be`) | 16-bit samples, plain and interlaced |
| `orientation-1.jpg` … `orientation-8.jpg` | Pillow | one picture (red, green, blue and yellow quarters, 32 × 16) stored turned and mirrored the eight ways EXIF orientation names |
| `redact-420.jpg`, `redact-420-restart.jpg`, `redact-444-restart.jpg`, `redact-gray.jpg`, `redact-progressive.jpg` | `python3 tools/make_redaction_fixtures.py tests/Arkki.Tests/Data/Images` (Pillow) | redaction's JPEG blanking: the word SECRET on a gradient, 96 × 64, with 4:2:0 and 4:4:4 sampling, restart markers, one grey component, and a progressive file that is removed whole |
