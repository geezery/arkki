using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Signing;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A supply agreement in Finnish: justified, hyphenated text in numbered clauses with lists inside lists, a fact box, a price annex and
/// two signature fields. The signed version carries two PAdES signatures with drawn appearances: the first certifies the document
/// and allows filling and signing only, the second locks every field.
/// </summary>
internal static class Agreement
{
    private static readonly Color Ink = Color.FromHex("#1B1B1F"), Wine = Color.FromHex("#6B1D2E"), Muted = Color.FromHex("#6D6A70"), Shade = Color.FromHex("#F5F1EE");
    private const string Buyer = "Saimaan Telakka Oy", Seller = "Teräsrakenne Halonen Oy";

    private static readonly (string Title, string[] Text, string[] List)[] Clauses =
    [
        ("Sopimuksen kohde", ["Toimittaja valmistaa ja toimittaa Tilaajalle liitteessä 1 luetellut teräsrakenteet asennusvalmiina. Toimitukseen kuuluvat valmistuspiirustukset, pintakäsittely, merkinnät ja kuljetus Tilaajan satamaan Savonlinnaan."],
            ["valmistuspiirustukset Tilaajan hyväksyttäviksi", "hitsaus standardin EN 1090-2 toteutusluokassa EXC3", "kuumasinkitys ja maalaus rasitusluokkaan C5-M"]),
        ("Toimitusaika ja viivästys", ["Rakenteet toimitetaan kolmessa erässä liitteen 1 aikataulun mukaan. Toimittaja ilmoittaa Tilaajalle viipymättä, jos toimitus uhkaa viivästyä, ja kertoo samalla viivästyksen syyn ja uuden arvioidun toimitusajan.",
            "Jos toimitus viivästyy Toimittajasta johtuvasta syystä, Tilaajalla on oikeus viivästyssakkoon. Sakko on yksi prosentti viivästyneen erän arvosta jokaiselta alkavalta viikolta, kuitenkin enintään kymmenen prosenttia."], []),
        ("Hinta ja maksaminen", ["Kauppahinta on 486 200,00 euroa, johon lisätään arvonlisävero. Hinta on kiinteä. Se maksetaan erissä, kun kunkin erän vastaanottotarkastus on hyväksytty. Maksuaika on kolmekymmentä päivää laskun päiväyksestä."],
            ["30 % valmistuspiirustusten hyväksymisen jälkeen", "60 % toimituserien mukaan", "10 % lopputarkastuksen jälkeen"]),
        ("Laatu ja tarkastukset", ["Tilaajalla on oikeus tarkastaa työn etenemistä Toimittajan konepajalla tavanomaisena työaikana. Jokaisesta hitsausliitoksesta laaditaan tarkastuspöytäkirja, joka luovutetaan Tilaajalle rakenteen mukana sähköisenä."], []),
        ("Takuu", ["Toimittaja antaa rakenteille kahden vuoden takuun, joka alkaa lopputarkastuksen hyväksymisestä. Pintakäsittelyn takuuaika on viisi vuotta. Takuu ei koske tavanomaista kulumista eikä vahinkoa, joka johtuu käyttöohjeiden vastaisesta käytöstä."], []),
        ("Vastuun rajoitus", ["Osapuolen vastuu toiselle aiheutuneesta vahingosta on enintään kauppahinnan suuruinen. Osapuoli ei vastaa välillisistä vahingoista, paitsi jos vahinko on aiheutettu tahallaan tai törkeällä huolimattomuudella."], []),
        ("Salassapito", ["Osapuolet pitävät salassa toisiltaan saamansa luottamukselliset tiedot ja käyttävät niitä vain tämän sopimuksen täyttämiseen. Velvollisuus on voimassa viisi vuotta sopimuksen päättymisestä."], []),
        ("Erimielisyydet", ["Sopimukseen sovelletaan Suomen lakia. Erimielisyydet ratkaistaan ensisijaisesti neuvottelemalla. Ellei ratkaisua löydy kolmessakymmenessä päivässä, asia ratkaistaan Etelä-Savon käräjäoikeudessa."], []),
    ];

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Toimitussopimus 2027-014", Seller, "fi");
        var type = new Typeset(doc);
        var hyphenator = new FinnishHyphenator();
        var body = new TextStyle(type.Serif, 10.5, Ink: Ink, LineHeight: 1.45) { Kerning = true, Ligatures = true };
        var head = new TextStyle(type.Sans, 10.5, Bold: true, Ink: Wine);
        var small = new TextStyle(type.Sans, 7.5, Ink: Muted);
        TextBlock Text(string text) => new(text, body, HAlign.Justify) { Hyphenator = hyphenator, MinLinesAtBreak = 2, SpaceAfter = 6 };

        Element Party(string role, string name, string id, string address, string contact) => new Column(
            new TextBlock(role.ToUpperInvariant(), small with { Bold = true, Ink = Wine }),
            new TextBlock(name, body with { Bold = true, Size = 13 }) { SpaceBefore = 2 },
            new TextBlock($"{id}\n{address}\nYhteyshenkilö: {contact}", new TextStyle(type.Sans, 8.5, Ink: Ink, LineHeight: 1.45)) { SpaceBefore = 3 });

        var clauses = new Column();
        for (int i = 0; i < Clauses.Length; i++)
        {
            var (title, texts, list) = Clauses[i];
            clauses.Add(new TextBlock($"{i + 1}   {title}", head) { HeadingLevel = 2, SpaceBefore = 12, SpaceAfter = 4 }.KeepWithNext());
            foreach (string text in texts) clauses.Add(Text(text));
            if (list.Length == 0) continue;
            var letters = new ListBlock(body, ListMarker.LowerLetter, 18) { Spacing = 2, Align = HAlign.Left };
            foreach (string item in list) letters.Add(item);
            clauses.Add(letters.Padding(18, 0, 0, 0).Space(0, 6));
        }

        var annex = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Auto(), HAlign.Right), new TableColumn(Len.Auto(), HAlign.Right), new TableColumn(Len.Auto(), HAlign.Right)])
            { HeaderRule = Wine, CellPaddingX = 6, CellPaddingY = 5, RowRule = Color.FromHex("#E4DDD9") };
        var figure = new TextStyle(type.Sans, 9, Ink: Ink);
        annex.SetHeader(figure with { Bold = true, Ink = Wine, Size = 8 }, "Erä", "Rakenne", "Paino, kg", "Toimitus", "Hinta, €");
        annex.AddRow(figure, "1", "Kansirakenteen palkit ja jäykisteet", "38 400", "30.4.2027", "171 900,00");
        annex.AddRow(figure, "2", "Portaat, hoitotasot ja kaiteet", "14 150", "11.6.2027", "142 600,00");
        annex.AddRow(figure, "3", "Mastojen jalustat, 4 kpl", "21 300", "20.8.2027", "171 700,00");
        annex.AddRow(new RowStyle(Background: Shade, RuleAbove: Wine), new TextBlock("Yhteensä", figure with { Bold = true }).SpanColumns(2), new TextBlock("73 850", figure with { Bold = true }, HAlign.Right), new TextBlock("", figure), new TextBlock("486 200,00", figure with { Bold = true }, HAlign.Right));

        // The fields are made where the layout puts the lines they stand on.
        Element Sign(string field, string role, string company) => new Column(
            new TextBlock(role, small),
            new Custom(74, (c, x, y, w) =>
            {
                c.SetStrokeColor(Muted);
                c.SetLineWidth(0.6);
                c.Line(x, y + 70, x + w, y + 70);
                c.Read(PdfTag.P, () => c.Page.AddSignatureField(field, x, y + 6, w, 60).Description = $"Allekirjoitus, {company}");
            }),
            new TextBlock(company, figure with { Bold = true }) { SpaceBefore = 4 });

        new FlowDocument
        {
            Margins = Margins.Mm(28, 18, 28, 16), HeaderGap = 22, FooterGap = 10,
            Header = p => p.IsFirst ? null : new Row().Add(Len.Star(), new TextBlock("Toimitussopimus 2027-014", small)).Add(Len.Star(), new TextBlock("Luottamuksellinen", small, HAlign.Right)),
            Footer = p => new TextBlock($"{p.PageNumber} / {p.PageCount}", small, HAlign.Center),
            Content = new Column(
                new TextBlock("Toimitussopimus", new TextStyle(type.Display, 34, Ink: Wine) { Kerning = true }) { HeadingLevel = 1 },
                new TextBlock("teräsrakenteiden valmistuksesta, nro 2027-014", body with { Italic = true, Size = 13, Ink = Muted }) { SpaceBefore = 2, SpaceAfter = 16 },
                new Row { Spacing = 24 }
                    .Add(Len.Star(), Party("Tilaaja", Buyer, "Y-tunnus 2345678-0", "Satamatie 3, 57130 Savonlinna", "Leena Karvinen"))
                    .Add(Len.Star(), Party("Toimittaja", Seller, "Y-tunnus 1234567-1", "Konepajankatu 11, 78200 Varkaus", "Matti Halonen"))
                    .Padding(16).Background(Shade, 5),
                clauses,
                new Column(
                    new TextBlock("Allekirjoitukset", head) { HeadingLevel = 2, SpaceBefore = 16, SpaceAfter = 4 },
                    Text("Tämä sopimus on allekirjoitettu sähköisesti. Kumpikin osapuoli saa siitä samanlaisen kappaleen."),
                    new Row { Spacing = 30 }.Add(Len.Star(), Sign("tilaaja", "Tilaajan puolesta", Buyer)).Add(Len.Star(), Sign("toimittaja", "Toimittajan puolesta", Seller)).Space(6)).KeepTogether(),
                new PageBreak(),
                new TextBlock("Liite 1", small with { Bold = true, Ink = Wine }),
                new TextBlock("Toimituserät ja hinnat", new TextStyle(type.Display, 22, Ink: Wine)) { HeadingLevel = 1, SpaceAfter = 12 },
                annex,
                new TextBlock("Hinnat ovat arvonlisäverottomia. Painot ovat teoreettisia ja perustuvat suunnitelmaan TR-2201, versio C.", small) { SpaceBefore = 8 }),
        }.RenderTo(doc);
        doc.Outline.Add("Sopimus", doc.Pages[0]);
        doc.Outline.Add("Liite 1: toimituserät ja hinnat", doc.Pages[^1]);
        return doc.ToArray();
    }

    /// <summary>The agreement signed by both parties, with certificates made for the purpose: no reader trusts them.</summary>
    public static byte[] BuildSigned()
    {
        using X509Certificate2 buyer = Certificate("Leena Karvinen", Buyer), seller = Certificate("Matti Halonen", Seller);
        byte[] once = PdfSigner.Sign(Build(), buyer, new PdfSignatureOptions
        {
            FieldName = "tilaaja", Reason = "Hyväksyn sopimuksen", Location = "Savonlinna", SigningTime = Typeset.Today,
            Certification = PdfCertificationLevel.FormFilling, Appearance = Appearance("Leena Karvinen"),
        });
        return PdfSigner.Sign(once, seller, new PdfSignatureOptions
        {
            FieldName = "toimittaja", Reason = "Hyväksyn sopimuksen", Location = "Varkaus", SigningTime = Typeset.Today.AddHours(3),
            FieldLock = PdfFieldLock.All, Appearance = Appearance("Matti Halonen"),
        });
    }

    private static PdfSignatureAppearance Appearance(string name) => new()
    {
        Border = false, Text = "",
        Draw = (doc, c) =>
        {
            PdfFont script = doc.AddFont(Faces.SerifItalic), sans = doc.AddFont(Faces.Sans);
            c.SetFillColor(Color.FromHex("#1C3F94"));
            c.Text(script, 21, 4, 30, name);
            c.SetFillColor(Muted);
            c.Text(sans, 6.5, 5, 45, "Allekirjoitettu sähköisesti");
            c.Text(sans, 6.5, 5, 54, "1.3.2027, PAdES");
        },
    };

    private static X509Certificate2 Certificate(string name, string company)
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={name}, O={company}, C=FI", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, critical: true));
        return request.CreateSelfSigned(Typeset.Today.AddYears(-1), Typeset.Today.AddYears(2));
    }
}
