# Arkki.Pdf.Fonts

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Fonts;`

| Type | Kind | Summary |
|---|---|---|
| [TrueTypeFont](#truetypefont-class) | class | Minimal, read-only TrueType and OpenType parser. |

## TrueTypeFont class

```csharp
public sealed class TrueTypeFont
```

Minimal, read-only TrueType and OpenType parser. Parses just what PDF embedding needs: metrics, the Unicode character map and, for TrueType (glyf) outlines, glyph locations for subsetting. OpenType fonts with CFF outlines are embedded whole, since Arkki does not subset CFF. Instances are immutable and safe to share between threads and documents.

### Properties

```csharp
short Ascender { get; }
```

Typographic ascender in design units.

```csharp
short CapHeight { get; }
```

Height of capital letters in design units.

```csharp
short Descender { get; }
```

Typographic descender in design units (negative).

```csharp
int GlyphCount { get; }
```

Number of glyphs in the font.

```csharp
bool IsCff { get; }
```

True for an OpenType font with CFF outlines ('OTTO'); it is embedded whole, not subset.

```csharp
bool IsFixedPitch { get; }
```

True for a monospaced font.

```csharp
double ItalicAngle { get; }
```

Slant in degrees counter-clockwise from vertical; 0 for an upright face.

```csharp
short LineGap { get; }
```

Recommended extra space between lines in design units.

```csharp
string PostScriptName { get; }
```

The font's PostScript name, used as its name in the PDF.

```csharp
short StrikeoutPosition { get; }
```

Top edge of a strikethrough line in design units above the baseline.

```csharp
short StrikeoutThickness { get; }
```

Thickness of a strikethrough line in design units.

```csharp
short UnderlinePosition { get; }
```

Top edge of an underline in design units, measured up from the baseline (negative: below it).

```csharp
short UnderlineThickness { get; }
```

Thickness of an underline in design units.

```csharp
int UnitsPerEm { get; }
```

Design units per em; other metrics are in these units.

```csharp
int WeightClass { get; }
```

Weight from 100 (thin) to 900 (black); 400 is regular, 700 bold.

```csharp
short XMax { get; }
```

Right edge of the glyph bounding box in design units.

```csharp
short XMin { get; }
```

Left edge of the glyph bounding box in design units.

```csharp
short YMax { get; }
```

Top edge of the glyph bounding box in design units.

```csharp
short YMin { get; }
```

Bottom edge of the glyph bounding box in design units.

### Methods

```csharp
int Advance(int glyph)
```

Advance width in font design units.

```csharp
int GlyphIndex(int codePoint)
```

Glyph index for a Unicode code point, or 0 (.notdef) when the font has no glyph for it.

```csharp
bool HasGlyph(int codePoint)
```

True when the font has a glyph for the Unicode code point.

```csharp
static TrueTypeFont Load(byte[] data)
```

Reads a .ttf or .otf file. Throws `InvalidDataException` for a file that is not a usable font.

```csharp
IReadOnlyList<Rune> MissingCharacters(string text)
```

The characters of `text` this font has no glyph for, each once, in the order they first occur. Line breaks, tabs and other control characters are left out, since text layout never draws them. An empty list means every character can be drawn. Use it to choose a font, or a fallback family (`FontFamily.Fallbacks`), before the text reaches a page, where a missing character shows as the font's empty box.

- `text`: The text to check, such as a customer's name or a whole template's data.
