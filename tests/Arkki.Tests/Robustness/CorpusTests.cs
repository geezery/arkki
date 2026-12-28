using System.Security.Cryptography;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The bytes of the documents in <see cref="Corpus"/> never change. The 1.1.0 hashes were made by compiling the same
/// corpus against the v1.1.0 source; the 1.2.0 ones by the 1.2.0 code, and
/// the 1.2.2 ones by compiling the corpus against the v1.2.2 source; the 1.3.0 and 1.3.1 ones by the code of those releases. A change that moves one of them breaks the promise
/// that a document using nothing new is written as before: find the cause, do not update the hash.
/// </summary>
internal static class CorpusTests
{
    private static readonly Dictionary<string, string> Expected = new(StringComparer.Ordinal)
    {
        ["1.1.0 text"] = "7252d6c3d07d7de8561832e597ca8e9d9747eee2fe688de84c543cfca1db502e",
        ["1.1.0 table"] = "ad22da20bafafb7151fd801984d28becedc1db88f063ff6b2fa53fbad73e79b4",
        ["1.1.0 canvas"] = "799821b015586ffed622c1441d561aa13fa403af8c84df1744b0f75737fb4cfc",
        ["1.1.0 form"] = "f394057541d1e1cefa4741a29688b5d7e2a1ced6efcf2c71845e2a3a2707e0fe",
        ["1.1.0 template"] = "4de881a55c8fc7cbefe9ddabef0ba2a36c1c7ef90a186671ebf3d08d8806d131",
        ["1.1.0 merged"] = "e01fd9193aa255947c99f3747f780c025d4a5a3af6a772f1b83a9265c5f26fd2",
        ["1.2.0 template"] = "4a09995e489a259d7da01d8e62b4b5f2565000519d11f46cd0e0ea2de4ce6375",
        ["1.2.0 field font"] = "8ad27018ea65d27caee3761bf5700910638858faa97a61ad9d8d7d6cbe4030dc",
        ["1.2.2 PDF/A-3b"] = "6a9fe6fae13c1a013fcc6134ecc398c4cee800538ad799d70168e420b634868f",
        ["1.2.2 CFF font"] = "4db6e531e7864bfeea488bd7d94067623644b268d42ac39a4be44c8dad0de05c",
        ["1.3.0 layout"] = "3f4b000e6f5f60bac06eeb8d500da9d502d188391a128ff3e6769ab003a36dab",
        ["1.3.0 CFF subset"] = "969e2bc365100d9379c07a1f59a621a14062944fc34641ffe84e0d9af57db9ef",
        // Changed once, on the owner's word (2026-12-28): the link's description is now also the name of its element
        // (/Alt), which is where a screen reader takes it from. It was 605ac658...; compared byte by byte, the file
        // differs by that entry of 32 bytes and the offsets after it, and by nothing else. And once more the same day, on
        // the owner's word to make every fix of the accessibility audit: the running head and the table's repeated header
        // row say what kind of decoration they are (/Artifact << /Type /Pagination ... >>), in the three content streams,
        // and nothing else differs. It was 1e142c45... then.
        ["1.3.0 tagged"] = "ae0da89c65d3103cfaa25e7754b4bc62533be7af302454e145fe7f887beb43ee",
        ["1.3.0 redaction"] = "be9036e035d8b2ff4dc14bf933936d65c9c2034e17f8a19b89c8b3e8c9a65658",
        ["1.3.1 template fields"] = "5a4f26f7fb326ac9d69f19f47b05b2bb2c50ac885496cc3df043a35b07766c08",
    };

    public static void Run()
    {
        foreach (var (name, pdf) in Corpus.Build(TestData.Root))
        {
            string hash = Convert.ToHexStringLower(SHA256.HashData(pdf));
            Check($"corpus: {name} is written as it always was", Expected.TryGetValue(name, out string? expected) && expected == hash, $"{name} {pdf.Length} {hash}");
        }
    }
}
