using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Files other producers wrote: a word on each is redacted, and afterwards Arkki's extractor, pypdf and poppler do
/// not find it; a byte search of every decoded stream finds it in none of the forms the source wrote it in.
/// </summary>
internal static class RedactionCorpusTests
{
    private static readonly (string File, string? Password)[] Files =
    [
        ("arkki-2pages", null), ("objstm", null), ("uncompressed", null), ("ghostscript", null), ("libreoffice", null),
        ("incremental", null), ("broken-xref", null), ("broken-objstm", null), ("link", null), ("quartz-links", null),
        ("reportlab-form", null), ("encrypted", "user"), ("encrypted-aes-256-r5", "user"),
    ];

    public static void Run()
    {
        foreach (var (file, password) in Files)
        {
            byte[] pdf = TestData.Pdf(file);
            var options = password is null ? null : new PdfReaderOptions { Password = password };
            PdfReader reader = options is null ? PdfReader.Open(pdf) : PdfReader.Open(pdf, options);
            string? word = Word(reader);
            if (word is null)
            {
                // No text Arkki can read: a file with none redacts an area; one whose content is in a filter Arkki
                // does not decode (ReportLab writes ASCII85) refuses, as a page that cannot be read must.
                try
                {
                    PdfRedactionResult area = PdfRedactor.Redact(pdf, plan => plan.Area(0, 50, 50, 100, 100), options);
                    Check($"corpus {file}: an area is redacted", PdfReader.Open(area.Pdf).PageCount == reader.PageCount);
                }
                catch (NotSupportedException) { Check($"corpus {file}: refuses content it cannot decode", file == "reportlab-form"); }
                continue;
            }
            byte[] before = Glyphs(reader, word);
            PdfRedactionResult result;
            try { result = PdfRedactor.Redact(pdf, plan => plan.Text(word), options); }
            catch (Exception e) { Check($"corpus {file}: redacts '{word}'", false, $"{e.GetType().Name}: {e.Message}"); continue; }
            var search = new PdfTextSearchOptions { IgnoreCase = true };
            PdfReader after = PdfReader.Open(result.Pdf);
            Check($"corpus {file}: Arkki no longer finds '{word}'", after.SearchText(word, search).Count == 0);
            Check($"corpus {file}: the other text stays", after.ExtractText().Length > 0);
            Check($"corpus {file}: pypdf does not find it", External.PyPdf(result.Pdf, "r = pypdf.PdfReader(sys.argv[1])\nprint(''.join(p.extract_text() or '' for p in r.pages))") is not { } py
                || !py.Contains(word, StringComparison.OrdinalIgnoreCase), word);
            Check($"corpus {file}: poppler does not find it", External.PopplerText(result.Pdf) is not { } pt || !pt.Contains(word, StringComparison.OrdinalIgnoreCase));
            string streams = RedactionTextTests.DecodedStreams(result.Pdf);
            Check($"corpus {file}: no literal of it in the bytes", !streams.Contains(word));
            Check($"corpus {file}: no UTF-16 of it in the bytes", !streams.Contains(System.Text.Encoding.Latin1.GetString(System.Text.Encoding.BigEndianUnicode.GetBytes(word))));
            Check($"corpus {file}: no hexadecimal of it in the bytes", !streams.Contains(Convert.ToHexString(System.Text.Encoding.Latin1.GetBytes(word)), StringComparison.OrdinalIgnoreCase));
            if (before.Length >= 4)
                Check($"corpus {file}: no glyph codes of it in the bytes", !streams.Contains(System.Text.Encoding.Latin1.GetString(before))
                    && !streams.Contains(Convert.ToHexString(before), StringComparison.OrdinalIgnoreCase));
            External.QpdfClean($"redaction corpus {file}", result.Pdf);
        }
    }

    /// <summary>The longest word of letters on the first page that has one: something every producer wrote as text.</summary>
    private static string? Word(PdfReader reader)
    {
        for (int i = 0; i < reader.PageCount; i++)
        {
            string? word = reader.ExtractText(i).Split([' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 4 && w.All(char.IsLetter)).OrderByDescending(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).FirstOrDefault();
            if (word is not null) return word;
        }
        return null;
    }

    /// <summary>The bytes the source's content stream shows the word with, when it is written in one string; empty when not found.</summary>
    private static byte[] Glyphs(PdfReader reader, string word)
    {
        // The word's codes in the content are whatever its font maps to its letters; the first string whose decoded
        // text equals the word is taken as it is written.
        foreach (ReaderPage page in reader.Pages)
        {
            if (reader.Resolve(page.Dict.Get("Contents")) is not PdfStream s) continue;
            byte[] content;
            try { content = reader.Decode(s); } catch (Exception) { continue; }
            var tokens = new Arkki.Pdf.Redaction.ContentTokenizer(content, 64, _ => null);
            try
            {
                while (tokens.Next(out var op))
                    foreach (PdfValue v in op.Operands.SelectMany(o => o is PdfArray a ? a.Items : [o]))
                        if (v is PdfString str && str.Bytes.Length >= word.Length && System.Text.Encoding.Latin1.GetString(str.Bytes) == word) return str.Bytes;
            }
            catch (InvalidDataException) { }
        }
        return [];
    }
}
