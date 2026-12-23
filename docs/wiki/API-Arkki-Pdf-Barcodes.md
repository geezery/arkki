# Arkki.Pdf.Barcodes

Generated from the code; see [[API Reference]] for the other namespaces. `using Arkki.Pdf.Barcodes;`

## Types

| Type | Kind | Summary |
|---|---|---|
| [BarcodeMatrix](#barcodematrix-class) | class | A barcode as a grid of dark and light modules. |
| [Code128](#code128-class) | class | Code 128 encoder (ISO/IEC 15417). |
| [DataMatrix](#datamatrix-class) | class | Data Matrix encoder (ISO/IEC 16022, ECC 200). |
| [Ean13](#ean13-class) | class | EAN-13 encoder (ISO/IEC 15420). |
| [IBarcodeSymbology](#ibarcodesymbology-interface) | interface | A barcode symbology. |
| [Itf14](#itf14-class) | class | ITF-14 encoder: a GTIN-14 in Interleaved 2 of 5 (ISO/IEC 16390) with bearer bars, as printed on cartons. |
| [Pdf417](#pdf417-class) | class | PDF417 encoder (ISO/IEC 15438), the stacked barcode of shipping labels and identity documents. |
| [QrCode](#qrcode-class) | class | QR code encoder (ISO/IEC 18004), versions 1 to 40. |
| [QrErrorCorrection](#qrerrorcorrection-enum) | enum | How much of a QR code may be damaged and still read; higher levels make a larger symbol. |

## BarcodeMatrix class

```csharp
public sealed class BarcodeMatrix
```

A barcode as a grid of dark and light modules. Linear symbologies have one row; their bars run the full height of the symbol. [`PdfCanvas.Barcode`](API-Arkki-Pdf#barcode) draws it as vector rectangles.

[All types](#types) · Members: [`Columns`](#columns), [`QuietZone`](#quietzone), [`Rows`](#rows), [`this[]`](#this)

### Constructors

```csharp
BarcodeMatrix(int columns, int rows, int quietZone)
```

A grid of light modules, for a symbology of your own to darken.

- `columns`: Width in modules.
- `rows`: Height in modules.
- `quietZone`: Light modules the symbology needs around the symbol for scanners.

### Properties

#### `Columns`

```csharp
int Columns { get; }
```

Width in modules, without the quiet zone.

#### `QuietZone`

```csharp
int QuietZone { get; }
```

The light margin, in modules, that scanners need on each side.

#### `Rows`

```csharp
int Rows { get; }
```

Height in modules (1 for a linear barcode).

#### `this[]`

```csharp
bool this[int x, int y] { get; set; }
```

True when the module at column `x`, row `y` is dark.

- `x`: The column, from 0 at the left to [`BarcodeMatrix.Columns`](#columns) − 1.
- `y`: The row, from 0 at the top to [`BarcodeMatrix.Rows`](#rows) − 1.

**Throws** `ArgumentOutOfRangeException`: The column or the row lies outside the symbol.

## Code128 class

```csharp
public sealed class Code128 : IBarcodeSymbology
```

Code 128 encoder (ISO/IEC 15417). Produces bar/space module widths that [`PdfCanvas.Bars`](API-Arkki-Pdf#bars) draws as vector rectangles, so the symbol is resolution independent. As an [`IBarcodeSymbology`](#ibarcodesymbology-interface) it encodes an even number of digits in character set C and other printable ASCII text in character set B.

[All types](#types) · Members: [`StartB`](#startb), [`StartC`](#startc), [`Stop`](#stop), [`CheckValue`](#checkvalue), [`Encode`](#encode), [`EncodeSetB`](#encodesetb), [`EncodeSetC`](#encodesetc), [`ToModules`](#tomodules), [`TotalModules`](#totalmodules)

### Fields

#### `StartB`

```csharp
const int StartB = 104
```

Code 128 symbol values: start code B, start code C and stop.

#### `StartC`

```csharp
const int StartC = 105
```

Code 128 symbol values: start code B, start code C and stop.

#### `Stop`

```csharp
const int Stop = 106
```

Code 128 symbol values: start code B, start code C and stop.

### Methods

#### `CheckValue`

```csharp
static int CheckValue(ReadOnlySpan<int> startAndData)
```

Modulo 103 check value over the start character and data values.

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

#### `EncodeSetB`

```csharp
static int[] EncodeSetB(ReadOnlySpan<char> text)
```

Symbol values for printable ASCII text in character set B: start, data, check, stop.

#### `EncodeSetC`

```csharp
static int[] EncodeSetC(ReadOnlySpan<char> digits)
```

Symbol values for an even-length digit string in character set C: start, one value per digit pair, modulo 103 check character, stop.

#### `ToModules`

```csharp
static byte[] ToModules(ReadOnlySpan<int> values)
```

Alternating bar/space widths in modules, starting with a bar.

#### `TotalModules`

```csharp
static int TotalModules(ReadOnlySpan<byte> modules)
```

The width of a bar/space run in modules.

## DataMatrix class

```csharp
public sealed class DataMatrix : IBarcodeSymbology
```

Data Matrix encoder (ISO/IEC 16022, ECC 200). The smallest square symbol that holds the text is used, from 10 × 10 to 144 × 144 modules. The text may hold ISO 8859-1 (Latin-1) characters; pairs of digits take half the room of other characters.

[All types](#types)

### Properties

#### `Gs1`

```csharp
bool Gs1 { get; init; }
```

Encodes GS1 data (GS1 DataMatrix), as on a pharmacy pack or a part label. The text is then a GS1 element string with each application identifier in parentheses, such as `(01)09506000134352(17)271231(10)A1B2`. The parentheses are not encoded; the symbol starts with FNC1, and an element whose length its identifier does not fix ends with FNC1.

### Methods

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

## Ean13 class

```csharp
public sealed class Ean13 : IBarcodeSymbology
```

EAN-13 encoder (ISO/IEC 15420). Takes 12 digits, or 13 with a check digit that must be right. The digits under the bars are not drawn; set them as text where the layout wants them.

[All types](#types)

### Methods

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

#### `WithCheckDigit`

```csharp
static string WithCheckDigit(string text)
```

Returns the 13 digits, computing the check digit when 12 are given.

## IBarcodeSymbology interface

```csharp
public interface IBarcodeSymbology
```

A barcode symbology. Implement it to add one that Arkki does not ship; the result draws and lays out like the built-in ones.

[All types](#types)

### Methods

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

## Itf14 class

```csharp
public sealed class Itf14 : IBarcodeSymbology
```

ITF-14 encoder: a GTIN-14 in Interleaved 2 of 5 (ISO/IEC 16390) with bearer bars, as printed on cartons. Takes 13 digits, or 14 with a check digit that must be right. The digits under the bars are not drawn; set them as text where the layout wants them.

The matrix is the whole symbol, so its [`BarcodeMatrix.QuietZone`](#quietzone) is zero: the light margins of ten narrow bars are inside it, and a bearer bar runs along the top and the bottom, over the margins too. Each bearer bar takes an eighth of the height. A wide bar is 2.5 times a narrow one, the ratio GS1 asks for, so a narrow bar is two modules wide.

[All types](#types)

### Methods

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

#### `WithCheckDigit`

```csharp
static string WithCheckDigit(string text)
```

Returns the 14 digits, computing the check digit when 13 are given.

## Pdf417 class

```csharp
public sealed class Pdf417 : IBarcodeSymbology
```

PDF417 encoder (ISO/IEC 15438), the stacked barcode of shipping labels and identity documents. The text may hold ISO 8859-1 (Latin-1) characters. Runs of 13 or more digits are packed as numbers, printable ASCII as text and the rest as bytes, so the symbol is as small as the data allows.

Each row of the symbol is three modules high in the matrix, the least a scanner should be given, so a box with the matrix's proportions draws a symbol that reads. A taller box makes taller rows.

[All types](#types)

### Properties

#### `Columns`

```csharp
int? Columns { get; init; }
```

The number of data columns, 1 to 30, for a label of a given width: the symbol is 17 × columns + 69 modules wide and grows in rows. Unset, the columns are chosen so that the symbol is about three times as wide as it is high.

#### `ErrorCorrectionLevel`

```csharp
int? ErrorCorrectionLevel { get; init; }
```

The error correction level, 0 to 8: level `n` adds 2ⁿ⁺¹ codewords and repairs about half as many damaged ones. Unset, the level the standard recommends for the amount of data is used: 2 for up to 40 codewords, 3 up to 160, 4 up to 320 and 5 above, or lower when the symbol would otherwise not hold the text.

### Methods

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

## QrCode class

```csharp
public sealed class QrCode : IBarcodeSymbology
```

QR code encoder (ISO/IEC 18004), versions 1 to 40. The text goes in one segment: numeric or alphanumeric mode when every character allows it, otherwise UTF-8 bytes. The smallest version that holds the text at the requested error correction level is used, with the mask that the standard's penalty rules score best.

[All types](#types)

### Constructors

```csharp
QrCode(QrErrorCorrection level = QrErrorCorrection.M)
```

### Properties

#### `Level`

```csharp
QrErrorCorrection Level { get; }
```

The error correction level: how much of the symbol may be damaged and still read.

### Methods

#### `Encode`

```csharp
BarcodeMatrix Encode(string text)
```

Encodes `text`; throws `ArgumentException` for text the symbology cannot hold.

## QrErrorCorrection enum

```csharp
public enum QrErrorCorrection
```

How much of a QR code may be damaged and still read; higher levels make a larger symbol.

| Value | Meaning |
|---|---|
| `L` | About 7 % may be damaged. |
| `M` | About 15 % may be damaged. |
| `Q` | About 25 % may be damaged. |
| `H` | About 30 % may be damaged. |

[All types](#types)
