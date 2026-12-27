using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>Two documents written from right to left: a quotation in Arabic and a letter in Hebrew.</summary>
internal static class RightToLeft
{
    private static readonly Color Green = Color.FromHex("#0F5C4D"), Pale = Color.FromHex("#EEF5F2"), Ink = Color.FromHex("#1E2A2A"), Muted = Color.FromHex("#5E6E6B");

    /// <summary>A number of several parts, such as a telephone number, kept in its own order: between the characters Unicode has for it.</summary>
    private static string Apart(string number) => $"\u2066{number}\u2069";

    /// <summary>
    /// A quotation in Arabic. One line, <see cref="FlowDocument.Direction"/>, turns the table, the rows, the list and the
    /// alignments; the numbers still line up on their decimal separators, and an English name keeps its own direction.
    /// </summary>
    public static byte[] BuildQuotation()
    {
        PdfDocument doc = Typeset.Document("عرض سعر رقم 2027-118", "شركة الميناء للتجهيزات", "ar");
        doc.PdfA = PdfAProfile.A2a;
        var type = new Typeset(doc);
        // Latin letters come from the font Plex Sans Arabic is drawn to stand beside.
        var arabic = new FontFamily(doc.AddFont(Faces.Arabic), doc.AddFont(Faces.ArabicBold)) { Fallbacks = [type.Sans] };
        PdfFont amiri = doc.AddFont(Faces.Naskh);
        var body = new TextStyle(arabic, 10, Ink: Ink, LineHeight: 1.6);
        TextStyle small = body with { Size = 8.5, Ink = Muted }, strong = body with { Bold = true }, white = strong with { Ink = Color.White };
        var title = new TextStyle(new FontFamily(amiri, amiri) { Fallbacks = [type.Sans] }, 30, Ink: Green, LineHeight: 1.4);

        var items = new Table([new(Len.Star()), new(Len.Pt(60)), new(Len.Pt(85)) { DecimalSeparator = '.' }, new(Len.Pt(90)) { DecimalSeparator = '.' }])
        {
            Header = [new TextBlock("الوصف", white), new TextBlock("الكمية", white, HAlign.Right), new TextBlock("سعر الوحدة", white, HAlign.Right), new TextBlock("المبلغ", white, HAlign.Right)],
            HeaderStyle = new RowStyle { Background = Green },
            Stripes = new RowStripes(Color.White, Pale),
            CellPaddingX = 6, CellPaddingY = 5,
        };
        decimal total = 0;
        foreach (var (what, count, price) in new[]
        {
            ("طاولة مكتب من خشب البلوط", 6, 1450.00m), ("كرسي مكتب قابل للضبط (Ergo 200)", 6, 890.50m), ("خزانة ملفات معدنية بأربعة أدراج", 3, 615.00m),
            ("مصباح مكتب LED", 6, 129.9m), ("التوصيل والتركيب", 1, 750.00m),
        })
        {
            total += count * price;
            items.AddRow(new TextBlock(what, body), new TextBlock(Typeset.Number(count, 0), body, HAlign.Right), new TextBlock(Typeset.Number(price), body), new TextBlock(Typeset.Number(count * price), body));
        }
        decimal vat = Math.Round(total * 0.05m, 2);
        void Sum(string what, decimal amount, TextStyle style) =>
            items.AddRow(new RowStyle { Background = Color.White, RuleAbove = Color.FromHex("#CADAD4") }, new TextBlock(what, style, HAlign.Right).SpanColumns(3), new TextBlock(Typeset.Number(amount), style));
        Sum("المجموع قبل الضريبة", total, body);
        Sum("ضريبة القيمة المضافة 5%", vat, body);
        Sum("المجموع بالدرهم الإماراتي", total + vat, strong);

        Element Party(string what, params string[] lines) => new Column([new TextBlock(what, small), new TextBlock(lines[0], strong), .. lines[1..].Select(l => new TextBlock(l, body))]);
        new FlowDocument
        {
            Direction = TextDirection.RightToLeft,
            Margins = Margins.Mm(20, 18, 20, 18),
            Footer = page => new Row().Add(Len.Star(), new TextBlock("شركة الميناء للتجهيزات", small)).Add(Len.Star(), new TextBlock($"صفحة {page.PageNumber} من {page.PageCount}", small, HAlign.Right)),
            Content = new Column(
                new Row { VerticalAlign = VAlign.Middle }
                    .Add(Len.Star(), new Column(new TextBlock("عَرْضُ سِعْر", title) { HeadingLevel = 1 }, new TextBlock($"رقم {Apart("2027-118")} بتاريخ 1 مارس 2027", small)))
                    .Add(Len.Pt(70), new BarcodeBox(new QrCode(), "https://example.com/q/2027-118", 70, 70) { Alt = "رمز لفتح عرض السعر على الويب" }),
                new Row { Spacing = 20 }
                    .Add(Len.Star(), Party("من", "شركة الميناء للتجهيزات", "شارع الكورنيش 14، أبوظبي", "الهاتف: " + Apart("+971 2 555 0118")))
                    .Add(Len.Star(), Party("إلى", "مكتب النخلة للهندسة", "برج البحر، الطابق 7، دبي", "عناية السيدة ليلى حدّاد")),
                new TextBlock("نشكركم على طلبكم، ويسعدنا أن نقدم لكم العرض التالي لتجهيز مكتبكم الجديد. تشمل الأسعار التوصيل إلى الموقع والتركيب وإزالة مواد التغليف، وهي سارية حتى 31 مارس 2027.", body, HAlign.Justify),
                items,
                new TextBlock("شروط العرض", body with { Size = 13, Bold = true, Ink = Green }) { HeadingLevel = 2 },
                new ListBlock(body, ListMarker.Number, 18)
                    .Add("مدة التسليم أربعة أسابيع من تاريخ تأكيد الطلب.")
                    .Add("يُدفع 30% عند الطلب والباقي بعد التركيب.")
                    .Add("الضمان سنتان على الأثاث، وخمس سنوات على هياكل الكراسي من طراز Ergo 200."),
                new TextBlock("يمكنكم قبول العرض بالرد على رسالتنا أو من خلال الرمز في أعلى الصفحة.", body)) { Spacing = 14 },
        }.RenderTo(doc);
        return doc.ToArray();
    }

    /// <summary>A letter in Hebrew with vowel signs in its heading, and an English paragraph that is set from left to right.</summary>
    public static byte[] BuildLetter()
    {
        PdfDocument doc = Typeset.Document("הזמנה לערב קריאה", "ספריית הגן", "he");
        doc.PdfA = PdfAProfile.A2a;
        var type = new Typeset(doc);
        var hebrew = new FontFamily(doc.AddFont(Faces.Hebrew), doc.AddFont(Faces.HebrewBold)) { Fallbacks = [type.Sans] };
        var body = new TextStyle(hebrew, 11, Ink: Ink, LineHeight: 1.55);
        TextStyle small = body with { Size = 9, Ink = Muted }, heading = body with { Size = 24, Bold = true, Ink = Green, LineHeight = 1.35 };
        TextBlock Line(string time, string what) => new($"{time}\t{what}", body) { TabStops = [new TabStop(70)] };

        new FlowDocument
        {
            Direction = TextDirection.RightToLeft,
            Margins = Margins.Mm(25, 22, 25, 20),
            Content = new Column(
                new Row().Add(Len.Star(), new Column(new TextBlock("ספריית הגן", body with { Bold = true }), new TextBlock("רחוב הזית 8, חיפה", small)))
                    .Add(Len.Star(), new TextBlock("1 במרץ 2027", small, HAlign.Right)),
                new TextBlock("עֶרֶב קְרִיאָה בַּסִּפְרִיָּה", heading) { HeadingLevel = 1, SpaceBefore = 26 },
                new TextBlock("לקוראות ולקוראים שלום,", body),
                new TextBlock("אנו שמחים להזמין אתכם לערב קריאה מיוחד ביום חמישי, 18 במרץ 2027, בשעה 19:00. הסופרת מאיה לוין תקרא מתוך ספרה החדש \"הגשר\" ותשוחח עם הקהל על הדרך מן הרעיון הראשון ועד לספר המודפס.", body, HAlign.Justify),
                Line("18:30", "קבלת פנים וכיבוד קל").Padding(10, 6, 10, 2).Background(Pale),
                Line("19:00", "קריאה מתוך הספר").Padding(10, 2, 10, 2).Background(Pale),
                Line("20:00", "שיחה, שאלות וחתימה על ספרים").Padding(10, 2, 10, 6).Background(Pale),
                new TextBlock([new TextSpan("הכניסה חופשית, אך מספר המקומות מוגבל (60). להרשמה כתבו אל ", body),
                    new TextSpan("evening@example.com", body with { Underline = true, Ink = Green }) { Link = new Uri("mailto:evening@example.com"), LinkDescription = "כתיבת דואר אלקטרוני לספרייה" },
                    new TextSpan(" עד 15 במרץ.", body)]) { SpaceBefore = 12 },
                new TextBlock("The reading is in Hebrew. A summary in English is handed out at the door, and questions are welcome in both languages.", small with { Ink = Ink }) { Language = "en", Direction = TextDirection.LeftToRight }
                    .Padding(12, 8, 12, 8).Border(Color.FromHex("#CADAD4")).Direction(TextDirection.LeftToRight).Space(12, 12),
                new TextBlock("להתראות,", body),
                new TextBlock("רותי אברהם, מנהלת הספרייה", body with { Bold = true })) { Spacing = 10 },
        }.RenderTo(doc);
        return doc.ToArray();
    }
}
