# Arkki.Pdf.Fonts

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Fonts;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [TrueTypeFont](#truetypefont-class) | class | Minimal, read-only TrueType and OpenType parser. |

## TrueTypeFont class

```csharp
public sealed class TrueTypeFont
```

Minimal, read-only TrueType and OpenType parser. Parses just what PDF embedding needs: metrics, the Unicode character map and, for TrueType (glyf) outlines, glyph locations for subsetting. CFF outlines are read when a font that has them is first subset. Instances are immutable and safe to share between threads and documents.

[All types](#types) · Members: [`Ascender`](#ascender), [`CapHeight`](#capheight), [`Descender`](#descender), [`GlyphCount`](#glyphcount), [`IsCff`](#iscff), [`IsFixedPitch`](#isfixedpitch), [`ItalicAngle`](#italicangle), [`LineGap`](#linegap), [`PostScriptName`](#postscriptname), [`StrikeoutPosition`](#strikeoutposition), [`StrikeoutThickness`](#strikeoutthickness), [`UnderlinePosition`](#underlineposition), [`UnderlineThickness`](#underlinethickness), [`UnitsPerEm`](#unitsperem), [`WeightClass`](#weightclass), [`XMax`](#xmax), [`XMin`](#xmin), [`YMax`](#ymax), [`YMin`](#ymin), [`Advance`](#advance), [`GlyphIndex`](#glyphindex), [`HasGlyph`](#hasglyph), [`Load`](#load), [`MissingCharacters`](#missingcharacters)

### Properties

#### `Ascender`

```csharp
short Ascender { get; }
```

Typographic ascender in design units.

#### `CapHeight`

```csharp
short CapHeight { get; }
```

Height of capital letters in design units.

#### `Descender`

```csharp
short Descender { get; }
```

Typographic descender in design units (negative).

#### `GlyphCount`

```csharp
int GlyphCount { get; }
```

Number of glyphs in the font.

#### `IsCff`

```csharp
bool IsCff { get; }
```

True for an OpenType font with CFF outlines ('OTTO'); see [`PdfDocument.SubsetCffFonts`](API-Arkki-Pdf#subsetcfffonts).

#### `IsFixedPitch`

```csharp
bool IsFixedPitch { get; }
```

True for a monospaced font.

#### `ItalicAngle`

```csharp
double ItalicAngle { get; }
```

Slant in degrees counter-clockwise from vertical; 0 for an upright face.

#### `LineGap`

```csharp
short LineGap { get; }
```

Recommended extra space between lines in design units.

#### `PostScriptName`

```csharp
string PostScriptName { get; }
```

The font's PostScript name, used as its name in the PDF.

#### `StrikeoutPosition`

```csharp
short StrikeoutPosition { get; }
```

Top edge of a strikethrough line in design units above the baseline.

#### `StrikeoutThickness`

```csharp
short StrikeoutThickness { get; }
```

Thickness of a strikethrough line in design units.

#### `UnderlinePosition`

```csharp
short UnderlinePosition { get; }
```

Top edge of an underline in design units, measured up from the baseline (negative: below it).

#### `UnderlineThickness`

```csharp
short UnderlineThickness { get; }
```

Thickness of an underline in design units.

#### `UnitsPerEm`

```csharp
int UnitsPerEm { get; }
```

Design units per em; other metrics are in these units.

#### `WeightClass`

```csharp
int WeightClass { get; }
```

Weight from 100 (thin) to 900 (black); 400 is regular, 700 bold.

#### `XMax`

```csharp
short XMax { get; }
```

Right edge of the glyph bounding box in design units.

#### `XMin`

```csharp
short XMin { get; }
```

Left edge of the glyph bounding box in design units.

#### `YMax`

```csharp
short YMax { get; }
```

Top edge of the glyph bounding box in design units.

#### `YMin`

```csharp
short YMin { get; }
```

Bottom edge of the glyph bounding box in design units.

### Methods

#### `Advance`

```csharp
int Advance(int glyph)
```

Advance width in font design units.

#### `GlyphIndex`

```csharp
int GlyphIndex(int codePoint)
```

Glyph index for a Unicode code point, or 0 (.notdef) when the font has no glyph for it.

#### `HasGlyph`

```csharp
bool HasGlyph(int codePoint)
```

True when the font has a glyph for the Unicode code point.

#### `Load`

```csharp
static TrueTypeFont Load(byte[] data)
```

Reads a .ttf or .otf file.

**Throws** `InvalidDataException`: The file is not a usable font.

**Throws** `NotSupportedException`: The file is a font collection (.ttc), or a font without a Unicode character map.

#### `MissingCharacters`

```csharp
IReadOnlyList<Rune> MissingCharacters(string text)
```

The characters of `text` this font has no glyph for, each once, in the order they first occur. Line breaks, tabs and other control characters are left out, since text layout never draws them. An empty list means every character can be drawn. Use it to choose a font, or a fallback family ([`FontFamily.Fallbacks`](API-Arkki-Pdf-Layout#fallbacks)), before the text reaches a page, where a missing character shows as the font's empty box.

- `text`: The text to check, such as a customer's name or a whole template's data.
