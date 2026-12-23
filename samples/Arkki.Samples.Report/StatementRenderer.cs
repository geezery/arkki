using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Report;

/// <summary>
/// Renders an account statement from one JSON template (<c>statement.json</c>) and one shared part (<c>letterhead.json</c>):
/// a table of accounts as groups of rows, automatic and decimal columns, striped rows, totals carried between pages, and a
/// theme for each company. The template is parsed once; binding it is cheap, and so is a second company's look.
/// </summary>
public static class StatementRenderer
{
    private static readonly DocumentTemplate Template = DocumentTemplate.Parse(Resource("statement.json"));
    private static readonly string Letterhead = Resource("letterhead.json");

    /// <summary>
    /// Renders <paramref name="statement"/> as <paramref name="brand"/> sends it. With <paramref name="accessible"/> it is
    /// a tagged document checked against PDF/UA-1, and <paramref name="archive"/> makes it an archival one.
    /// </summary>
    public static PdfDocument Render(Statement statement, StatementBrand brand, DateTimeOffset? date = null, bool accessible = false, PdfAProfile archive = PdfAProfile.None)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(brand);
        var doc = new PdfDocument { Language = "en", PdfUA1 = accessible, PdfA = archive };
        doc.Info.Title = $"Account statement {statement.Number}";
        doc.Info.Author = brand.Company;
        doc.Info.CreationDate = date;
        var fonts = new FontFamily(doc.AddFont(brand.Regular), doc.AddFont(brand.Bold));
        var resources = new TemplateResources { Theme = brand.Theme }
            .AddFont("sans", fonts)
            .AddImage("logo", brand.Logo)
            .AddPart("letterhead", Letterhead);
        Template.Bind(resources, Data(statement, brand)).RenderTo(doc);
        return doc;
    }

    /// <summary>The data the template reads. A template formats nothing: every amount and date is written here.</summary>
    private static TemplateData Data(Statement s, StatementBrand brand)
    {
        string Money(decimal value) => brand.Numbers.Number(value);
        string Date(DateOnly d) => d.ToString(brand.DateFormat, CultureInfo.InvariantCulture);
        decimal running = 0;
        var accounts = new List<TemplateData>();
        foreach (StatementAccount account in s.Accounts)
        {
            var entries = new List<TemplateData>();
            foreach (StatementEntry e in account.Entries)
            {
                running += e.Amount;
                // The running total of the last row before a page break is what "carried forward" shows.
                entries.Add(new TemplateData().Set("date", Date(e.Date)).Set("text", e.Text).Set("amount", Money(e.Amount)).Set("running", Money(running)));
            }
            accounts.Add(new TemplateData().Set("account", account.Name).Set("balance", Money(account.Balance)).Set("entries", entries).Set("running", Money(running)));
        }
        return new TemplateData()
            .Set("company", brand.Company).Set("companyAddress", brand.Address)
            .Set("number", s.Number).Set("customer", s.Customer).Set("street", s.Street).Set("city", s.City)
            .Set("customerNumber", s.CustomerNumber).Set("period", s.Period)
            .Set("separator", brand.Numbers.DecimalSeparator.ToString())
            .Set("running", Money(0))
            .Set("total", Money(s.Accounts.Sum(a => a.Balance)))
            .Set("accounts", accounts);
    }

    private static string Resource(string name)
    {
        using Stream stream = typeof(StatementRenderer).Assembly.GetManifestResourceStream("Arkki.Samples.Report." + name)
            ?? throw new InvalidOperationException($"The sample's {name} is missing from the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
