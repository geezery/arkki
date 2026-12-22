using Arkki.Pdf;
using Arkki.Pdf.Barcodes;

namespace Arkki.Samples.Finvoice;

/// <summary>
/// The Finnish credit transfer form (tilisiirtolomake) as specified in Finance Finland's
/// "Tilisiirto-opas", section 2.16. The form is 210 mm × 4 inches and sits at the bottom of the
/// page. Its grid is defined in tenths of an inch horizontally and twelfths of an inch
/// vertically; those values are used here exactly as given in the guide.
/// <para>In a tagged document each field is a paragraph of its label and its value, in the order a payer needs them, and
/// the form's lines are decoration.</para>
/// </summary>
public static class GiroSlip
{
    public const double HeightMm = 101.6;

    // Horizontal grid (mm from the left paper edge).
    internal const double XLabel = 20.32;            // 8/10"
    internal const double XCentre = 111.76;          // + 36/10"
    internal const double XRight = 203.20;           // + 36/10"
    // The guide's model does not dimension the two dividers below; they are placed on the same
    // 1/10" grid to match the proportions of the model drawing.
    internal const double XReferenceValue = XCentre + 15.24;   // 6/10"
    internal const double XEuro = XCentre + 48.26;             // 19/10"

    // Vertical grid (mm from the top of the form), cumulative twelfths of an inch.
    private static double T(int twelfths) => twelfths * 25.4 / 12;
    internal static readonly double YAccount = T(8);      // payee account row: 8/12"
    internal static readonly double YPayee = T(15);       // payee row: 7/12"
    internal static readonly double YReferenceTop = T(27);
    internal static readonly double YSignature = T(29);   // payer block: 14/12"
    internal static readonly double YPayerEnd = T(31);    // signature row: 2/12"
    internal static readonly double YFormEnd = T(35);     // from-account / due date / amount row: 4/12"

    private const double ThinMm = 0.13, ThickMm = 0.50;
    private const double LabelSize = 7, LegalSize = 6, TitleSize = 8, DataSize = 10;
    private const double QrGapMm = 2;
    private const double LineMm = 4.3;

    /// <summary>The parts of the form in the order they are read.</summary>
    private enum Part { Title, PayeeAccount, Payee, Message, Payer, Reference, FromAccount, DueDate, Amount, Signature, Barcode, Qr, LegalText }

    /// <summary>Draws the form at the bottom of a page of the given height (points).</summary>
    public static void Draw(PdfCanvas c, double pageHeight, GiroData data, GiroStyle style)
    {
        double top = pageHeight - Unit.Mm(HeightMm);
        double X(double mm) => Unit.Mm(mm);
        double Y(double mm) => top + Unit.Mm(mm);
        PdfFont regular = style.Fonts.Regular, bold = style.Fonts.Bold;
        GiroTexts t = style.Texts;

        // ---- Pre-printed form ----------------------------------------------------------------
        c.SetStrokeColor(style.FormColor);
        c.SetLineWidth(Unit.Mm(ThinMm));
        c.Line(0, Y(0), X(XRight), Y(0));
        c.Line(X(XLabel + 9), Y(YSignature), X(XCentre - 5), Y(YSignature));

        c.SetLineWidth(Unit.Mm(ThickMm));
        c.Line(0, Y(YAccount), X(XCentre), Y(YAccount));
        c.Line(0, Y(YPayee), X(XCentre), Y(YPayee));
        c.Line(X(XCentre), Y(YReferenceTop), X(XRight), Y(YReferenceTop));
        c.Line(0, Y(YPayerEnd), X(XRight), Y(YPayerEnd));
        c.Line(0, Y(YFormEnd), X(XRight), Y(YFormEnd));
        c.Line(X(XLabel), Y(0), X(XLabel), Y(YPayee));
        c.Line(X(XLabel), Y(YPayerEnd), X(XLabel), Y(YFormEnd));
        c.Line(X(XCentre), Y(0), X(XCentre), Y(YFormEnd));
        c.Line(X(XReferenceValue), Y(YReferenceTop), X(XReferenceValue), Y(YFormEnd));
        c.Line(X(XEuro), Y(YPayerEnd), X(XEuro), Y(YFormEnd));

        // What the form says is collected by its part, the label before the value, and drawn part by part.
        var parts = new SortedDictionary<Part, List<Action>>();
        void Add(Part part, Action draw)
        {
            if (!parts.TryGetValue(part, out List<Action>? list)) parts.Add(part, list = []);
            list.Add(draw);
        }
        // The space after each line is for a screen reader, which would else join the last word to the next line's first.
        void Write(Part part, PdfFont font, double size, Color color, double x, double y, string text) => Add(part, () =>
        {
            c.SetFillColor(color);
            c.Text(font, size, x, y, text + " ");
        });
        void Label(Part part, double x, double y, string text) => Write(part, regular, LabelSize, style.FormColor, x, y, text);
        double labelRight = X(XLabel - 1.2);
        void Labels(Part part, double firstBaselineMm, string[] lines, double step = 2.8)
        {
            for (int i = 0; i < lines.Length; i++)
                Label(part, labelRight - regular.Width(lines[i], LabelSize), Y(firstBaselineMm + i * step), lines[i]);
        }
        Labels(Part.PayeeAccount, 4.6, t.PayeeAccount);
        Labels(Part.Payee, YAccount + 6.2, t.Payee);
        Labels(Part.Payer, YPayee + 4.2, t.Payer);
        Labels(Part.Signature, YSignature - 0.7, t.Signature, step: 3.2);
        Labels(Part.FromAccount, YPayerEnd + 3.4, t.FromAccount);

        Label(Part.PayeeAccount, X(XLabel + 1.5), Y(3.2), t.Iban);
        Label(Part.Reference, X(XCentre + 1.3), Y(YReferenceTop + 3.2), t.Reference[0]);
        Label(Part.Reference, X(XCentre + 1.3), Y(YReferenceTop + 6.0), t.Reference[1]);
        Label(Part.DueDate, X(XCentre + 1.3), Y(YPayerEnd + 3.2), t.DueDate[0]);
        Label(Part.DueDate, X(XCentre + 1.3), Y(YPayerEnd + 6.0), t.DueDate[1]);
        Label(Part.Amount, X(XEuro + 1.3), Y(YPayerEnd + 3.2), t.Euro);

        // Form title, reading upwards beside the payer block.
        string title = t.Title;
        double titleWidth = bold.Width(title, TitleSize);
        Add(Part.Title, () =>
        {
            c.SetFillColor(style.FormColor);
            c.TextRotated(bold, TitleSize, X(4.6), Y((YPayee + YPayerEnd) / 2) + titleWidth / 2, 90, title);
        });

        for (int i = 0; i < t.LegalText.Length; i++)
            Write(Part.LegalText, regular, LegalSize, style.FormColor, X(XLabel + 105 + 21.2), Y(YFormEnd + 4.8 + i * 2.45), t.LegalText[i]);

        // ---- Variable data -------------------------------------------------------------------
        void Data(Part part, double x, double y, string text) => Write(part, regular, DataSize, Color.Black, x, y, text);
        void Lines(Part part, List<string> lines, double x, double firstBaseline, int maxLines)
        {
            for (int i = 0; i < Math.Min(maxLines, lines.Count); i++) Data(part, x, firstBaseline + i * Unit.Mm(LineMm), lines[i]);
        }
        double dataLeft = X(XLabel + 2.5);

        double accountBaseline = data.Accounts.Count <= 1 ? 9.8 : 7.0;
        for (int i = 0; i < Math.Min(3, data.Accounts.Count); i++)
        {
            FinvoiceAccount account = data.Accounts[i];
            Data(Part.PayeeAccount, dataLeft, Y(accountBaseline + i * 4.2), Iban.Format(account.Iban));
            if (!string.IsNullOrWhiteSpace(account.Bic))
                Data(Part.PayeeAccount, X(XLabel + 56), Y(accountBaseline + i * 4.2), account.Bic);
        }

        Lines(Part.Payee, data.PayeeLines, dataLeft, Y(YAccount + 5.6), maxLines: 2);
        Lines(Part.Payer, data.PayerLines, dataLeft, Y(YPayee + 5.6), maxLines: 6);

        // Finance Finland's QR guideline: the code's top right corner goes to the form's top right
        // corner, clear of the ruling and at least 2 mm from other marks, and the code grows to
        // the left and downwards with its data. The EPC's definition sets error correction level M;
        // four modules of 0.5 mm make the 2 mm, which is also the light margin a QR code needs.
        BarcodeMatrix? qr = string.IsNullOrEmpty(data.PaymentQr) ? null : new QrCode(QrErrorCorrection.M).Encode(data.PaymentQr);
        double qrSide = Unit.Mm((qr?.Columns ?? 0) * style.QrModuleMm);
        double qrMargin = Unit.Mm(Math.Max(QrGapMm, (qr?.QuietZone ?? 0) * style.QrModuleMm));

        // The message shares its box with the code: lines beside it wrap short of its margin, those below it at the form's edge.
        double messageLeft = X(XCentre + 3), messageTop = Y(6.0);
        double RoomForMessage(int line)
        {
            bool beside = qr is not null && messageTop + line * Unit.Mm(LineMm) - regular.Ascent * DataSize < Y(0) + 2 * qrMargin + qrSide;
            return (beside ? X(XRight) - 2 * qrMargin - qrSide : X(XRight - 2)) - messageLeft;
        }
        Lines(Part.Message, Wrap(data.MessageLines, text => regular.Width(text, DataSize), RoomForMessage), messageLeft, messageTop, maxLines: 12);

        if (!string.IsNullOrWhiteSpace(data.Reference))
            Data(Part.Reference, X(XReferenceValue + 3), Y(YReferenceTop + 5.7), PaymentReference.Format(data.Reference));
        if (data.DueDate is { } due)
            Data(Part.DueDate, X(XReferenceValue + 3), Y(YPayerEnd + 5.7), FiFormat.Date(due));
        if (data.Amount is { } amount)
            Data(Part.Amount, X(XRight - 4) - regular.Width(FiFormat.Money(amount), DataSize), Y(YPayerEnd + 5.7), FiFormat.Money(amount));

        // ---- Bank barcode --------------------------------------------------------------------
        // Starts 8/10" from the left edge, which doubles as the 20 mm quiet zone; the legal text
        // on the right begins more than 20 mm after the longest allowed symbol.
        if (data.Barcode is { Length: 54 } digits)
        {
            byte[] modules = Code128.ToModules(Code128.EncodeSetC(digits));
            double moduleWidth = Unit.Mm(style.BarcodeWidthMm) / Code128.TotalModules(modules);
            Add(Part.Barcode, () =>
            {
                c.SetFillColor(Color.Black);
                c.Bars(modules, X(XLabel), Y(YFormEnd + 2.2), moduleWidth, Unit.Mm(style.BarcodeHeightMm));
            });
        }

        // ---- Payment QR code -----------------------------------------------------------------
        if (qr is not null)
        {
            Add(Part.Qr, () =>
            {
                c.SetFillColor(Color.Black);
                c.Barcode(qr, X(XRight) - qrMargin - qrSide, Y(0) + qrMargin, qrSide, qrSide);
            });
        }

        c.BeginTag(PdfTag.Sect);
        foreach (var (part, draws) in parts)
        {
            c.BeginTag(part switch { Part.Title => PdfTag.H2, Part.Barcode or Part.Qr => PdfTag.Figure, _ => PdfTag.P },
                part switch { Part.Barcode => t.BarcodeAlt, Part.Qr => t.QrAlt, _ => null });
            foreach (Action draw in draws) draw();
            c.EndTag();
        }
        c.EndTag();
    }

    /// <summary>
    /// Breaks lines between words to the room each line of the result has. A word with more letters than a line of its
    /// own holds is cut.
    /// </summary>
    private static List<string> Wrap(List<string> lines, Func<string, double> width, Func<int, double> room)
    {
        var wrapped = new List<string>();
        foreach (string line in lines)
        {
            string rest = line.Trim();
            while (width(rest) > room(wrapped.Count))
            {
                int fits = rest.Length - 1;
                while (fits > 1 && width(rest[..fits]) > room(wrapped.Count)) fits--;
                int space = rest.LastIndexOf(' ', fits);
                if (space > 0) fits = space;
                else if (fits > 1 && char.IsHighSurrogate(rest[fits - 1])) fits--;
                if (fits <= 0) break;
                wrapped.Add(rest[..fits].TrimEnd());
                rest = rest[fits..].TrimStart();
            }
            wrapped.Add(rest);
        }
        return wrapped;
    }
}
