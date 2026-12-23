using Arkki.Samples.Showcase;

// Usage: Arkki.Samples.Showcase [folder] [name ...]
//   Writes every document of the showcase, or the named ones, to the folder (samples/output/showcase by default).
//        Arkki.Samples.Showcase --examples
//   Prints the examples whose result is text: reading, searching, layout reports, checking signatures.
if (args is ["--examples"])
{
    foreach (var (name, run) in ExampleCatalog.Items) Console.WriteLine($"== {name}\n{run()}");
    return;
}
//        Arkki.Samples.Showcase --template template.json data.json out.pdf
//   Makes a PDF from a template and data of your own, with the fonts and the picture of the samples.
if (args is ["--template", var template, var data, var output])
{
    File.WriteAllBytes(output, JsonDocuments.Build(Path.GetFileNameWithoutExtension(output), File.ReadAllBytes(template), File.ReadAllBytes(data)));
    return;
}
string folder = args.Length > 0 ? args[0] : Path.Combine("samples", "output", "showcase");
Directory.CreateDirectory(folder);
foreach (ShowcaseItem item in ShowcaseCatalog.Items)
{
    if (args.Length > 1 && !args[1..].Contains(item.Name)) continue;
    byte[] pdf = item.Build();
    File.WriteAllBytes(Path.Combine(folder, item.Name + ".pdf"), pdf);
    Console.WriteLine($"{item.Name,-24} {pdf.Length / 1024.0,8:F1} kB  {item.Title}");
}
