namespace Arkki.Pdf.Barcodes;

/// <summary>
/// Reed-Solomon error correction over GF(256), as QR codes and Data Matrix add it. The two codes differ only in the
/// field's polynomial and in the first root of the generator: α⁰ for QR codes, α¹ for Data Matrix.
/// </summary>
/// <param name="fieldPolynomial">The polynomial that reduces products, with its x⁸ bit: 0x11D for QR, 0x12D for Data Matrix.</param>
/// <param name="firstRoot">The generator's first root, α to some power; the others follow it by powers of α (2).</param>
internal sealed class ReedSolomon(int fieldPolynomial, int firstRoot)
{
    private int Multiply(int x, int y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * fieldPolynomial);
            z ^= (y >> i & 1) * x;
        }
        return z;
    }

    /// <summary>The generator polynomial's coefficients from the highest power down, the leading 1 left out.</summary>
    public byte[] Generator(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        int root = firstRoot;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                result[j] = (byte)Multiply(result[j], root);
                if (j + 1 < degree) result[j] ^= result[j + 1];
            }
            root = Multiply(root, 2);
        }
        return result;
    }

    /// <summary>The error correction codewords of the data: its remainder after division by the generator.</summary>
    public byte[] Remainder(ReadOnlySpan<byte> data, byte[] generator)
    {
        var result = new byte[generator.Length];
        foreach (byte b in data)
        {
            int factor = b ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (int i = 0; i < result.Length; i++) result[i] ^= (byte)Multiply(generator[i], factor);
        }
        return result;
    }
}
