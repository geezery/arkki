#!/usr/bin/env python3
"""Makes src/Arkki.Pdf.Invoicing/Model/CodeLists.cs: the code lists an e-invoice is checked against.

The lists are those of the published checks, so that Arkki and a receiver agree on what a code is:

  python3 tools/make_code_lists.py EN16931 PEPPOL

EN16931 is a checkout of https://github.com/ConnectingEurope/eInvoicing-EN16931 at a release tag
(validation-1.3.17), and PEPPOL one of https://github.com/OpenPEPPOL/peppol-bis-invoice-3 at a release
tag (3.1.0). The lists of EN 16931 change twice a year, in spring and in autumn; run this then, give the
versions below, and read the difference before committing it."""
import os, re, sys, textwrap
import xml.etree.ElementTree as ET

EN_VERSION, PEPPOL_VERSION = "1.3.17", "3.1.0"
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
SCH = "{http://purl.oclc.org/dsdl/schematron}"

def en16931(checkout):
    """The codes of each BR-CL rule: the long literal its test looks the value up in."""
    lists = {}
    root = ET.parse(os.path.join(checkout, "ubl", "schematron", "codelist", "EN16931-UBL-codes.sch")).getroot()
    for check in root.iter(SCH + "assert"):
        literals = re.findall(r"contains\(\s*'( [^']+ )'", check.get("test"))
        if literals:
            lists[check.get("id")] = max(literals, key=len).split()
    return lists

def peppol(checkout):
    """The lists Peppol narrows: the variables of its rules."""
    root = ET.parse(os.path.join(checkout, "rules", "sch", "PEPPOL-EN16931-UBL.sch")).getroot()
    found = {}
    for let in root.iter(SCH + "let"):
        match = re.fullmatch(r"\s*tokenize\('([^']+)',\s*'\\s'\)\s*", let.get("value"))
        if match:
            found[let.get("name")] = match.group(1).split()
    return found

def field(name, summary, codes):
    codes = list(dict.fromkeys(codes))
    rows = textwrap.wrap(" ".join(codes), 180, break_long_words=False, break_on_hyphens=False)
    text = " \" +\n        \"".join(rows)
    return f"    /// <summary>{summary}</summary>\n    public static readonly HashSet<string> {name} = Set(\n        \"{text}\");\n"

def narrowed(name, whole, summary, codes, of):
    """A list of Peppol's: its own codes when it differs from that of the standard, and the standard's list itself when it does not."""
    if set(codes) != set(of):
        return field(name, summary, codes)
    return f"    /// <summary>{summary} In these versions the same as the list of the standard.</summary>\n    public static readonly HashSet<string> {name} = {whole};\n"

def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    en, pe = en16931(sys.argv[1]), peppol(sys.argv[2])
    out = [
        "namespace Arkki.Pdf.Invoicing;\n",
        "/// <summary>",
        "/// The lists a code of an invoice is looked up in, as the published checks have them: those of EN 16931 from its validation",
        f"/// artefacts {EN_VERSION}, and the ones Peppol narrows from Peppol BIS Billing {PEPPOL_VERSION}. Written by tools/make_code_lists.py and not",
        "/// edited by hand: the lists change twice a year, and the tool says how to take the new ones.",
        "/// </summary>",
        "internal static class CodeLists",
        "{",
        f"    /// <summary>Where the lists are from, for a message that names them.</summary>\n    public const string Version = \"EN 16931 code lists {EN_VERSION}, Peppol BIS Billing {PEPPOL_VERSION}\";\n",
        field("Countries", "ISO 3166-1, with 1A and XI (Kosovo and Northern Ireland): BR-CL-14.", en["BR-CL-14"]),
        field("Currencies", "ISO 4217: BR-CL-04.", en["BR-CL-04"]),
        narrowed("PeppolCurrencies", "Currencies", "The currencies Peppol takes: PEPPOL-EN16931-CL007.", pe["ISO4217"], en["BR-CL-04"]),
        field("PaymentMeans", "UNTDID 4461, the ways to pay: BR-CL-16.", en["BR-CL-16"]),
        field("AllowanceReasons", "UNTDID 5189, why a discount is given: BR-CL-19.", en["BR-CL-19"]),
        field("ChargeReasons", "UNTDID 7161, what a charge is for: BR-CL-20.", en["BR-CL-20"]),
        narrowed("PeppolChargeReasons", "ChargeReasons", "The reasons for a charge that Peppol takes: PEPPOL-EN16931-CL003.", pe["UNCL7161"], en["BR-CL-20"]),
        field("VatExemptions", "The VATEX list, why no tax is charged: BR-CL-22.", en["BR-CL-22"]),
        field("Identifiers", "ISO 6523, the lists a company number or an item number is from: BR-CL-11 and BR-CL-21.", en["BR-CL-11"]),
        field("ElectronicAddresses", "The EAS list, the kinds of electronic address: BR-CL-25.", en["BR-CL-25"]),
        narrowed("PeppolElectronicAddresses", "ElectronicAddresses", "The kinds of electronic address Peppol takes: PEPPOL-EN16931-CL008.", pe["eaid"], en["BR-CL-25"]),
        field("Units", "UN/ECE Recommendation 20, and Recommendation 21 with an X before each code: BR-CL-23.", en["BR-CL-23"]),
        "    private static HashSet<string> Set(string codes) => [.. codes.Split(' ')];",
        "}",
    ]
    if pe["UNCL5189"] != en["BR-CL-19"]:
        sys.exit("Peppol's list of discount reasons is no longer that of EN 16931: give it a field of its own.")
    path = os.path.join(ROOT, "src", "Arkki.Pdf.Invoicing", "Model", "CodeLists.cs")
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write("\n".join(out) + "\n")
    print(f"{os.path.relpath(path)}: " + ", ".join(f"{len(v)} {k}" for k, v in sorted(en.items()) if k in ("BR-CL-04", "BR-CL-11", "BR-CL-14", "BR-CL-16", "BR-CL-20", "BR-CL-22", "BR-CL-23", "BR-CL-25")))

main()
