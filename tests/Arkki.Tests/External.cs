using System.Diagnostics;

namespace Arkki.Tests;

/// <summary>
/// Other programs' opinion of a file Arkki wrote: qpdf (structure), pdfinfo and pdftotext (poppler), Python's pypdf, and
/// zxing-cpp for barcodes.
/// Each check runs when its tool is installed and is reported as skipped when it is not, so the suite runs anywhere and
/// checks more where it can.
/// </summary>
internal static class External
{
    public static int Skipped { get; private set; }
    private static readonly HashSet<string> Missing = [];
    internal readonly record struct ProcessResult(int Exit, string StandardOutput, string StandardError)
    {
        public string Output => StandardOutput + StandardError;
    }

    /// <summary>Runs a tool on the file; null when the tool is not installed.</summary>
    public static ProcessResult? Run(string tool, byte[] pdf, params string[] args) => RunOn(tool, pdf, ".pdf", args);

    /// <summary>The same for a file of another kind: some tools go by the end of its name.</summary>
    public static ProcessResult? RunOn(string tool, byte[] pdf, string extension, params string[] args)
    {
        if (Missing.Contains(tool)) { Skipped++; return null; }
        if (tool.StartsWith("pdf", StringComparison.Ordinal) && Probed.Add(tool) && !IsPoppler(tool))
        {
            Missing.Add(tool);
            Skipped++;
            Console.WriteLine($"skip  {tool} is not poppler's: its checks are skipped");
            return null;
        }
        string path = Path.Combine(Path.GetTempPath(), $"arkki-{Guid.NewGuid():N}{extension}");
        File.WriteAllBytes(path, pdf);
        try
        {
            var psi = new ProcessStartInfo(tool)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
                StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
            };
            // Python on Windows writes in the console's code page unless told otherwise.
            psi.Environment["PYTHONUTF8"] = "1";
            foreach (string a in args) psi.ArgumentList.Add(a == "{file}" ? path : a);
            using var p = Process.Start(psi)!;
            // Both pipes are read at once: a tool that fills one while the other is being read would wait forever.
            Task<string> errors = p.StandardError.ReadToEndAsync();
            Task<string> text = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(120_000))
            {
                p.Kill(entireProcessTree: true);
                return new(-1, "", $"{tool} did not finish in two minutes.");
            }
            return new(p.ExitCode, text.GetAwaiter().GetResult(), errors.GetAwaiter().GetResult());
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Missing.Add(tool);
            Skipped++;
            Console.WriteLine($"skip  {tool} is not installed: its checks are skipped");
            return null;
        }
        finally { File.Delete(path); }
    }

    private static readonly HashSet<string> Probed = [];

    /// <summary>
    /// True when the tool is poppler's or is not installed at all (then running it reports it missing). Git for Windows
    /// ships Xpdf's pdftotext under the same name, with other options and output, so its opinion is not asked.
    /// </summary>
    private static bool IsPoppler(string tool)
    {
        try
        {
            var psi = new ProcessStartInfo(tool) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            psi.ArgumentList.Add("-v");
            using var p = Process.Start(psi)!;
            string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(60_000);
            return output.Contains("poppler", StringComparison.OrdinalIgnoreCase);
        }
        catch (System.ComponentModel.Win32Exception) { return true; }
    }

    /// <summary>qpdf finds no syntax or stream errors (warnings fail too). True when qpdf is not installed.</summary>
    public static void QpdfClean(string name, byte[] pdf, string? password = null)
    {
        // ARKKI_KEEP_FILES names a folder: every file checked here is also saved there, to look at in a viewer.
        if (Environment.GetEnvironmentVariable("ARKKI_KEEP_FILES") is { Length: > 0 } keep)
        {
            Directory.CreateDirectory(keep);
            File.WriteAllBytes(Path.Combine(keep, string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '-')) + ".pdf"), pdf);
        }
        var r = password is null ? Run("qpdf", pdf, "--check", "{file}") : Run("qpdf", pdf, "--check", "--password=" + password, "{file}");
        if (r is null) return;
        Assert.Check($"{name}: qpdf --check", r.Value.Exit == 0 && r.Value.Output.Contains("No syntax or stream encoding errors"), r.Value.Output.Trim());
    }

    /// <summary>pdftotext's text of the file, or null when poppler is not installed.</summary>
    public static string? PopplerText(byte[] pdf, string? password = null) =>
        (password is null ? Run("pdftotext", pdf, "{file}", "-") : Run("pdftotext", pdf, "-upw", password, "{file}", "-"))?.Output;

    /// <summary>As <see cref="PopplerText"/>, with the text in columns as it stands on the page, not one column after another.</summary>
    public static string? PopplerLayout(byte[] pdf) => Run("pdftotext", pdf, "-layout", "{file}", "-")?.Output;

    public static string? PdfInfo(byte[] pdf, params string[] extra) => Run("pdfinfo", pdf, [.. extra, "{file}"])?.Output;

    /// <summary>Runs a Python snippet with pypdf on the file (as sys.argv[1]); null when Python or pypdf is missing.</summary>
    public static string? PyPdf(byte[] pdf, string script)
    {
        if (!HasPythonModule(pdf, "pypdf")) return null;
        var r = Run("python3", pdf, "-c", "import sys, pypdf\n" + script, "{file}");
        if (r is not { } result) return null;
        if (result.Exit == 0) return result.StandardOutput;
        Assert.Check("pypdf script runs successfully", false, result.Output);
        return null;
    }

    public static bool HasPythonModule(byte[] pdf, string module)
    {
        var probe = Run("python3", pdf, "-c", $"import {module}", "{file}");
        if (probe is not { } result) return false;
        if (result.Exit == 0) return true;
        Skipped++;
        Console.WriteLine($"skip  Python could not import {module}: {result.Output.Trim()}");
        return false;
    }

    /// <summary>Renders the first page with pdftoppm to RGB pixels; null when poppler is not installed.</summary>
    public static (int Width, int Height, byte[] Rgb)? Render(byte[] pdf, int dpi = 72)
    {
        string root = Path.Combine(Path.GetTempPath(), $"arkki-{Guid.NewGuid():N}");
        var r = Run("pdftoppm", pdf, "-r", dpi.ToString(System.Globalization.CultureInfo.InvariantCulture), "-f", "1", "-l", "1", "-singlefile", "{file}", root);
        if (r is null) return null;
        string ppm = root + ".ppm";
        if (!File.Exists(ppm)) { Assert.Check("pdftoppm renders the page", false, r.Value.Output); return null; }
        byte[] d = File.ReadAllBytes(ppm);
        File.Delete(ppm);
        // P6 header: magic, width, height, maxval, each followed by whitespace.
        int pos = 0;
        string Token()
        {
            while (char.IsWhiteSpace((char)d[pos])) pos++;
            int start = pos;
            while (!char.IsWhiteSpace((char)d[pos])) pos++;
            return System.Text.Encoding.ASCII.GetString(d, start, pos - start);
        }
        Token();
        int w = int.Parse(Token()), h = int.Parse(Token());
        Token();
        pos++;
        return (w, h, d[pos..]);
    }

    /// <summary>A barcode another program read from a page: its symbology, its symbology identifier, its bytes and its text.</summary>
    internal readonly record struct DecodedBarcode(string Format, string Identifier, byte[] Bytes, string Text);

    /// <summary>
    /// The barcodes zxing-cpp reads from the first page as poppler renders it; null when poppler, Python or the
    /// zxingcpp module is missing. The text of a GS1 symbol comes back as an element string with parentheses.
    /// </summary>
    public static List<DecodedBarcode>? DecodeBarcodes(byte[] pdf, int dpi = 200)
    {
        if (!HasPythonModule(pdf, "zxingcpp")) return null;
        if (Render(pdf, dpi) is not { } image) return null;
        byte[] header = System.Text.Encoding.ASCII.GetBytes($"P6\n{image.Width} {image.Height}\n255\n");
        // The pixels are handed over as a height × width × 3 buffer, so the script needs no imaging module.
        const string script = """
            import sys, zxingcpp
            d = open(sys.argv[1], 'rb').read()
            p = 0; t = []
            while len(t) < 4:
                while d[p:p+1].isspace(): p += 1
                s = p
                while not d[p:p+1].isspace(): p += 1
                t.append(d[s:p])
            w, h = int(t[1]), int(t[2])
            image = memoryview(d[p+1:p+1+w*h*3]).cast('B', shape=[h, w, 3])
            for b in zxingcpp.read_barcodes(image):
                print(str(b.format).replace(' ', ''), b.symbology_identifier, b.bytes.hex(), b.text.encode('utf-8').hex(), sep='|')
            """;
        var r = Run("python3", [.. header, .. image.Rgb], "-c", script, "{file}");
        if (r is not { } result) return null;
        if (result.Exit != 0) { Assert.Check("zxing-cpp reads the rendered page", false, result.Output); return null; }
        var found = new List<DecodedBarcode>();
        foreach (string line in result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] f = line.Split('|');
            found.Add(new(f[0], f[1], Convert.FromHexString(f[2]), System.Text.Encoding.UTF8.GetString(Convert.FromHexString(f[3]))));
        }
        return found;
    }
}
