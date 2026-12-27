#!/usr/bin/env bash
set -euo pipefail

packages="$(cd "$1" && pwd)"
version="$2"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT
cd "$work"

cat > NuGet.Config <<'EOF'
<configuration>
  <packageSources>
    <clear />
    <add key="artifacts" value="packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="artifacts">
      <package pattern="Arkki.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOF

ln -s "$packages" packages
cat > Smoke.csproj <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Arkki.Pdf.Signing" Version="[$version]" />
    <PackageReference Include="Arkki.Pdf.Invoicing" Version="[$version]" />
  </ItemGroup>
</Project>
EOF

cat > Program.cs <<'EOF'
using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;

var doc = new PdfDocument();
doc.AddPage();
using var key = RSA.Create(2048);
var request = new CertificateRequest("CN=Arkki Package Smoke Test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
var now = DateTimeOffset.UtcNow;
using var cert = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
byte[] pdf = PdfSigner.Sign(doc.ToArray(), cert);
var signatures = PdfSignatureVerifier.Verify(pdf);
if (PdfReader.Open(pdf).PageCount != 1 || signatures.Count != 1 || !signatures[0].IsIntact)
    throw new InvalidOperationException("The installed packages did not produce a readable PDF with an intact signature.");

// The field's text is in Helvetica, which the file only names: the letters for it have to be in the package.
var form = new PdfDocument();
form.AddPage().AddTextField("name", x: 50, y: 50, width: 200, height: 20, value: "Smoke");
var picture = PdfReader.Open(form.ToArray()).RenderPage(0);
if (!picture.IsComplete || picture.Issues.Count != 1 || picture.ToPng().Length < 1000)
    throw new InvalidOperationException("The installed packages did not draw a page.");

var invoice = new Invoice
{
    Number = "1", IssueDate = new(2026, 11, 27), DueDate = new(2026, 12, 27),
    Seller = new() { Name = "Seller Oy", VatNumber = "FI12345671", Address = new() { Country = "FI" } },
    Buyer = new() { Name = "Buyer Oy", Address = new() { Country = "FI" } },
};
invoice.Lines.Add(new() { Name = "Work", UnitPrice = 100, VatRate = 25.5m });
if (InvoiceXml.Read(InvoiceXml.Write(invoice, InvoiceFormat.FacturX)).Invoice.Totals?.Payable != 125.5m)
    throw new InvalidOperationException("The installed packages did not write and read an e-invoice.");
EOF

dotnet restore Smoke.csproj --configfile NuGet.Config --packages "$work/cache"
dotnet run --project Smoke.csproj -c Release --no-restore
