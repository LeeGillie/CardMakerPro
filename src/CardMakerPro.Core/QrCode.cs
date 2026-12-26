using System.Text;

namespace CardMakerPro;

/// <summary>
/// A QR code (ISO/IEC 18004, model 2, byte mode, versions 1 to 40). Error correction starts at
/// M (15 % of the code can be damaged) and rises to Q or H when that needs no larger code.
/// </summary>
public sealed class QrCode
{
    public int Version { get; }
    public int Size { get; }
    /// <summary>'M', 'Q' or 'H'.</summary>
    public char Level { get; }
    private readonly bool[,] _dark, _fixed;

    /// <summary>True for a dark module; row then column.</summary>
    public bool this[int y, int x] => _dark[y, x];

    // Error-correction bytes per block and number of blocks, versions 1-40, for M, Q, H.
    private static readonly int[][] EccPerBlock =
    [
        [10,16,26,18,24,16,18,22,22,26,30,22,22,24,24,28,28,26,26,26,26,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28,28],
        [13,22,18,26,18,24,18,22,20,24,28,26,24,20,30,24,28,28,26,30,28,30,30,30,30,28,30,30,30,30,30,30,30,30,30,30,30,30,30,30],
        [17,28,22,16,22,28,26,26,24,28,24,28,22,24,24,30,28,28,26,28,30,24,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30,30],
    ];
    private static readonly int[][] Blocks =
    [
        [1,1,1,2,2,4,4,4,5,5,5,8,9,9,10,10,11,13,14,16,17,17,18,20,21,23,25,26,28,29,31,33,35,37,38,40,43,45,47,49],
        [1,1,2,2,4,4,6,6,8,8,8,10,12,16,12,17,16,18,21,20,23,23,25,27,29,34,34,35,38,40,43,45,48,51,53,56,59,62,65,68],
        [1,1,2,4,4,4,5,6,8,8,11,11,16,16,18,16,19,21,25,25,25,34,30,32,35,37,40,42,45,48,51,54,57,60,63,66,70,74,77,81],
    ];
    private const string Levels = "MQH";
    private static readonly int[] FormatBits = [0, 3, 2];                             // M=00, Q=11, H=10

    public static QrCode Create(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Type what the QR code should hold first.");
        byte[] data = Encoding.UTF8.GetBytes(text.Trim());
        for (int v = 1; v <= 40; v++)
        {
            int need = 4 + (v < 10 ? 8 : 16) + data.Length * 8;
            if (need > DataBytes(v, 0) * 8) continue;
            int level = 0;
            while (level < 2 && need <= DataBytes(v, level + 1) * 8) level++;
            return new QrCode(v, level, data);
        }
        throw new ArgumentException("That is too long for a QR code. A web address works best.");
    }

    private static int RawBits(int v)
    {
        int r = (16 * v + 128) * v + 64;
        if (v >= 2) { int n = v / 7 + 2; r -= (25 * n - 10) * n - 55; if (v >= 7) r -= 36; }
        return r;
    }

    private static int DataBytes(int v, int level) => RawBits(v) / 8 - EccPerBlock[level][v - 1] * Blocks[level][v - 1];

    private QrCode(int version, int level, byte[] data)
    {
        Version = version; Level = Levels[level]; Size = version * 4 + 17;
        _dark = new bool[Size, Size]; _fixed = new bool[Size, Size];

        var bits = new List<bool>();
        void Put(int val, int n) { for (int i = n - 1; i >= 0; i--) bits.Add((val >> i & 1) != 0); }
        Put(4, 4); Put(data.Length, version < 10 ? 8 : 16);
        foreach (byte b in data) Put(b, 8);
        int room = DataBytes(version, level) * 8;
        Put(0, Math.Min(4, room - bits.Count));
        Put(0, (8 - bits.Count % 8) % 8);
        for (int pad = 0xEC; bits.Count < room; pad ^= 0xEC ^ 0x11) Put(pad, 8);
        var words = new byte[room / 8];
        for (int i = 0; i < bits.Count; i++) if (bits[i]) words[i >> 3] |= (byte)(0x80 >> (i & 7));

        FixedPatterns();
        Place(Interleave(words, version, level));

        int best = 0; long low = long.MaxValue;
        for (int m = 0; m < 8; m++)
        {
            Mask(m); Format(level, m);
            long p = Penalty();
            if (p < low) { low = p; best = m; }
            Mask(m);                                                                  // a mask undoes itself
        }
        Mask(best); Format(level, best);
    }

    private void Set(int x, int y, bool dark) { _dark[y, x] = dark; _fixed[y, x] = true; }

    private void FixedPatterns()
    {
        for (int i = 0; i < Size; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        foreach (var (cx, cy) in new[] { (3, 3), (Size - 4, 3), (3, Size - 4) })
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy, d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (x >= 0 && x < Size && y >= 0 && y < Size) Set(x, y, d != 2 && d != 4);
                }
        var at = AlignmentCentres();
        for (int i = 0; i < at.Length; i++)
            for (int j = 0; j < at.Length; j++)
            {
                if (i == 0 && j == 0 || i == 0 && j == at.Length - 1 || i == at.Length - 1 && j == 0) continue;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++) Set(at[i] + dx, at[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
        Format(0, 0);                                                                 // reserves the space
        if (Version >= 7)
        {
            int rem = Version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int b = Version << 12 | rem;
            for (int i = 0; i < 18; i++) { bool on = (b >> i & 1) != 0; int p = Size - 11 + i % 3, q = i / 3; Set(p, q, on); Set(q, p, on); }
        }
    }

    private int[] AlignmentCentres()
    {
        if (Version == 1) return [];
        int n = Version / 7 + 2, step = Version == 32 ? 26 : (Version * 4 + n * 2 + 1) / (n * 2 - 2) * 2;
        var r = new int[n];
        r[0] = 6;
        for (int i = n - 1, pos = Size - 7; i >= 1; i--, pos -= step) r[i] = pos;
        return r;
    }

    private void Format(int level, int mask)
    {
        int data = FormatBits[level] << 3 | mask, rem = data;
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int b = (data << 10 | rem) ^ 0x5412;
        bool On(int i) => (b >> i & 1) != 0;
        for (int i = 0; i <= 5; i++) Set(8, i, On(i));
        Set(8, 7, On(6)); Set(8, 8, On(7)); Set(7, 8, On(8));
        for (int i = 9; i < 15; i++) Set(14 - i, 8, On(i));
        for (int i = 0; i < 8; i++) Set(Size - 1 - i, 8, On(i));
        for (int i = 8; i < 15; i++) Set(8, Size - 15 + i, On(i));
        Set(8, Size - 8, true);
    }

    private static byte[] Interleave(byte[] data, int v, int level)
    {
        int blocks = Blocks[level][v - 1], ecc = EccPerBlock[level][v - 1], raw = RawBits(v) / 8;
        int shortBlocks = blocks - raw % blocks, shortLen = raw / blocks - ecc;
        var div = Divisor(ecc);
        var d = new List<byte[]>(); var e = new List<byte[]>();
        for (int i = 0, k = 0; i < blocks; i++)
        {
            int n = shortLen + (i < shortBlocks ? 0 : 1);
            var part = data[k..(k + n)]; k += n;
            d.Add(part); e.Add(Remainder(part, div));
        }
        var r = new List<byte>(raw);
        for (int i = 0; i <= shortLen; i++) foreach (var b in d) if (i < b.Length) r.Add(b[i]);
        for (int i = 0; i < ecc; i++) foreach (var b in e) r.Add(b[i]);
        return [.. r];
    }

    private static byte Mul(byte x, byte y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= (y >> i & 1) * x; }
        return (byte)z;
    }

    private static byte[] Divisor(int degree)
    {
        var r = new byte[degree];
        r[degree - 1] = 1;
        byte root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++) { r[j] = Mul(r[j], root); if (j + 1 < degree) r[j] ^= r[j + 1]; }
            root = Mul(root, 2);
        }
        return r;
    }

    private static byte[] Remainder(byte[] data, byte[] div)
    {
        var r = new byte[div.Length];
        foreach (byte b in data)
        {
            byte f = (byte)(b ^ r[0]);
            Array.Copy(r, 1, r, 0, r.Length - 1);
            r[^1] = 0;
            for (int i = 0; i < r.Length; i++) r[i] ^= Mul(div[i], f);
        }
        return r;
    }

    private void Place(byte[] words)
    {
        int i = 0;
        for (int right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int v = 0; v < Size; v++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j, y = (right + 1 & 2) == 0 ? Size - 1 - v : v;
                    if (_fixed[y, x] || i >= words.Length * 8) continue;
                    _dark[y, x] = (words[i >> 3] >> (7 - (i & 7)) & 1) != 0;
                    i++;
                }
        }
    }

    private void Mask(int m)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (!_fixed[y, x])
                    _dark[y, x] ^= m switch
                    {
                        0 => (x + y) % 2 == 0, 1 => y % 2 == 0, 2 => x % 3 == 0, 3 => (x + y) % 3 == 0,
                        4 => (x / 3 + y / 2) % 2 == 0, 5 => x * y % 2 + x * y % 3 == 0,
                        6 => (x * y % 2 + x * y % 3) % 2 == 0, _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    };
    }

    private long Penalty()
    {
        long p = 0; int dark = 0;
        ReadOnlySpan<bool> finder = [true, false, true, true, true, false, true];
        for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < Size; a++)
            {
                int run = 0; bool last = false;
                for (int b = 0; b < Size; b++)
                {
                    bool c = At(pass, a, b);
                    if (b > 0 && c == last) { run++; if (run == 5) p += 3; else if (run > 5) p++; } else { run = 1; last = c; }
                    if (b + 7 > Size) continue;
                    bool hit = true;
                    for (int k = 0; k < 7 && hit; k++) hit = At(pass, a, b + k) == finder[k];
                    if (hit && (Light(pass, a, b - 4, b) || Light(pass, a, b + 7, b + 11))) p += 40;
                }
            }
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                if (_dark[y, x]) dark++;
                if (x + 1 < Size && y + 1 < Size && _dark[y, x] == _dark[y, x + 1] && _dark[y, x] == _dark[y + 1, x] && _dark[y, x] == _dark[y + 1, x + 1]) p += 3;
            }
        int total = Size * Size;
        return p + (long)(Math.Ceiling(Math.Abs(dark * 20L - total * 10L) / (double)total) - 1) * 10;
    }

    private bool At(int pass, int a, int b) => pass == 0 ? _dark[a, b] : _dark[b, a];
    private bool Light(int pass, int a, int from, int to)
    {
        for (int b = from; b < to; b++) if (b >= 0 && b < Size && At(pass, a, b)) return false;
        return true;
    }
}
