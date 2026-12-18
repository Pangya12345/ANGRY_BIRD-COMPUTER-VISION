using System.IO;

/// <summary>Unpacks "deflate" data. Browsers' builds lack the native library behind System.IO.Compression, so this does it in plain C#.</summary>
public static class Inflate
{
    static readonly int[] lengthBase = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258 };
    static readonly int[] lengthExtra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0 };
    static readonly int[] farBase = { 1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577 };
    static readonly int[] farExtra = { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13 };
    static readonly int[] codeOrder = { 16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15 };

    /// <summary>A prefix code: how many codes there are of each length, and their symbols in order.</summary>
    class Code
    {
        public readonly int[] count = new int[16], symbol;
        public Code(int[] lengths, int from, int n)
        {
            symbol = new int[n];
            for (int i = 0; i < n; i++) count[lengths[from + i]]++;
            count[0] = 0;
            var start = new int[16];
            for (int i = 1; i < 15; i++) start[i + 1] = start[i] + count[i];
            for (int i = 0; i < n; i++) if (lengths[from + i] != 0) symbol[start[lengths[from + i]]++] = i;
        }
    }

    /// <summary>The caller knows the unpacked size.</summary>
    public static byte[] Unpack(byte[] data, int size)
    {
        var to = new byte[size];
        int at = 0, done = 0, held = 0, bits = 0;

        int Bits(int n)
        {
            while (bits < n) { held |= data[at++] << bits; bits += 8; }
            int value = held & (1 << n) - 1;
            held >>= n;
            bits -= n;
            return value;
        }
        int Next(Code code)
        {
            int value = 0, first = 0, index = 0;
            for (int length = 1; length < 16; length++)
            {
                if (bits == 0) { held = data[at++]; bits = 8; }
                value |= held & 1;
                held >>= 1;
                bits--;
                int count = code.count[length];
                if (value - count < first) return code.symbol[index + value - first];
                index += count;
                first = first + count << 1;
                value <<= 1;
            }
            throw new InvalidDataException("Damaged level file");
        }

        bool last;
        do
        {
            last = Bits(1) == 1;
            int kind = Bits(2);
            if (kind == 0)
            {
                held = bits = 0;
                int n = data[at] | data[at + 1] << 8;
                at += 4;
                System.Buffer.BlockCopy(data, at, to, done, n);
                at += n;
                done += n;
                continue;
            }
            var lengths = new int[320];
            int letters = 288, fars = 30;
            if (kind == 1)
            {
                for (int i = 0; i < 288; i++) lengths[i] = i < 144 ? 8 : i < 256 ? 9 : i < 280 ? 7 : 8;
                for (int i = 0; i < 30; i++) lengths[288 + i] = 5;
            }
            else
            {
                letters = Bits(5) + 257;
                fars = Bits(5) + 1;
                int codes = Bits(4) + 4;
                var small = new int[19];
                for (int i = 0; i < codes; i++) small[codeOrder[i]] = Bits(3);
                var code = new Code(small, 0, 19);
                for (int i = 0; i < letters + fars;)
                {
                    int s = Next(code);
                    if (s < 16) { lengths[i++] = s; continue; }
                    int value = s == 16 ? lengths[i - 1] : 0, repeat = s == 16 ? 3 + Bits(2) : s == 17 ? 3 + Bits(3) : 11 + Bits(7);
                    while (repeat-- > 0) lengths[i++] = value;
                }
            }
            Code letter = new Code(lengths, 0, letters), far = new Code(lengths, letters, fars);
            while (true)
            {
                int s = Next(letter);
                if (s == 256) break;
                if (s < 256) { to[done++] = (byte)s; continue; }
                int length = lengthBase[s - 257] + Bits(lengthExtra[s - 257]), f = Next(far), back = farBase[f] + Bits(farExtra[f]);
                for (; length > 0; length--, done++) to[done] = to[done - back];
            }
        }
        while (!last);
        if (done != size) throw new InvalidDataException("Level file of the wrong size");
        return to;
    }
}
