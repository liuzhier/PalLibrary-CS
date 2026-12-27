#nullable disable
using System;
using System.IO;

namespace PalLib;

/// <summary>
/// The workspace unpak (0x10002B1C) decodes into, word_1000D564.
///
/// Every call starts by copying the 0x118C-byte template at unk_1000C3D4 over
/// the workspace, so the model always begins from the same initial state.  The
/// template is one flat ushort array read through four windows; every window is
/// addressed with byte offsets ("node numbers", always even):
///
///   0x0000..  weight[0x282]  W[node &gt;&gt; 1]        node weight
///   0x0504..  son[0x281]     F[node &gt;&gt; 1]        first child, sibling is node + 2
///   0x0A06..  parent[0x381]  P[node &gt;&gt; 1]        parent link, 0 terminates
///   0x0F08..  leaf[0x142]    L[symbol]           2 * symbol
///
/// The leaf window starts at word 0x784, i.e. byte 0xF08, which in the DLL's
/// address space is word_1000E46C -- the table sub_10002C11 uses to turn a
/// symbol into a workspace offset.  Those 704 bytes are zero in the shipped
/// PALOLD.DLL, but the template copy fills them with 0, 2, 4, ... 0x280, 0
/// before the first symbol is decoded, so at run time the entry for symbol s is
/// exactly 2 * s.  That also explains why sub_10002BC2 walks
/// word_1000E46C[symbol] while sub_10002C11 reads word_1000E46C + a1: both see
/// the freshly copied window, not the file image.
/// </summary>
internal static unsafe class PakTree
{
    /// <summary>0x8C6 words = 0x118C bytes, the size unpak copies.</summary>
    public const int StateWords = 0x8C6;

    /// <summary>0x141: 256 literals plus 64 match lengths plus the end code.</summary>
    public const int SymbolCount = 0x141;

    /// <summary>First node number that denotes a leaf instead of an inner node.</summary>
    private const int LeafBase = 0x502;

    /// <summary>0x500: the root node; its parent slot is the last template entry.</summary>
    private const int Root = 0x500;

    /// <summary>Byte offset of the son window inside the workspace.</summary>
    private const int SonBase = 0x282;

    /// <summary>Byte offset of the parent window inside the workspace.</summary>
    private const int ParentBase = 0x503;

    /// <summary>Byte offset of the leaf window inside the workspace.</summary>
    private const int LeafWindow = 0x784;

    /// <summary>The 321 leaves the rebuild pass refreshes (0x141).</summary>
    private const int RebuildSymbols = 0x141;

    /// <summary>Run time workspace, word_1000D564.</summary>
    private static readonly ushort[] State = new ushort[StateWords];

    /// <summary>
    /// The DLL has one global workspace and is not reentrant; the gate only
    /// keeps two managed callers from corrupting the single copy.
    /// </summary>
    private static readonly object Gate = new object();

    /// <summary>The rep movsd at 0x10002B22.</summary>
    public static void Reset() => Array.Copy(Tables.HuffmanModel, State, StateWords);

    // ------------------------------------------------------------------ views ----

    /// <summary>W[node &gt;&gt; 1] -- the node weight.</summary>
    private static ref ushort Weight(int node) => ref State[node >> 1];

    /// <summary>F[node &gt;&gt; 1] -- the first child of an inner node.</summary>
    private static ushort Son(int node) => State[SonBase + (node >> 1)];

    private static void SetSon(int node, int value) => State[SonBase + (node >> 1)] = (ushort)value;

    /// <summary>P[node &gt;&gt; 1] -- the parent link, 0 at the root.</summary>
    private static ushort Parent(int node) => State[ParentBase + (node >> 1)];

    private static void SetParent(int node, int value) => State[ParentBase + (node >> 1)] = (ushort)value;

    /// <summary>L[symbol] -- the workspace offset of a leaf (2 * symbol).</summary>
    private static ushort Leaf(int symbolBytes) => State[LeafWindow + (symbolBytes >> 1)];

    // ------------------------------------------------------------------- bits ----

    /// <summary>0x10002CC4: bt dword [esi], ecx -- bit 0 of a byte first.</summary>
    private static bool ReadBit(byte* stream, uint bit)
        => ((stream[bit >> 3] >> (int)(bit & 7)) & 1) != 0;

    /// <summary>
    /// 0x10002B61: mov eax, [esi + eax] / shr eax, cl -- a little-endian dword
    /// read at the current byte, shifted down by the bit position in that byte.
    /// Like the original this may read up to three bytes past the last consumed
    /// byte, so the packed buffer must have that much readable tail (the MKF
    /// reader always hands out whole file images, as the VB code did).
    /// </summary>
    private static uint Peek32(byte* stream, uint bit)
    {
        var p = stream + (bit >> 3);
        var dword = (uint)(p[0] | (p[1] << 8) | (p[2] << 16) | (p[3] << 24));
        return dword >> (int)(bit & 7);
    }

    // ----------------------------------------------------------- model update ----

    /// <summary>
    /// sub_10002CB1 (0x10002CB1): walk from the root, one stream bit per inner
    /// node, until a leaf is reached; returns the symbol and consumes the bits.
    /// </summary>
    public static ushort DecodeSymbol(byte* stream, ref uint bitPosition)
    {
        var node = Root;

        while (true)
        {
            node = Son(node);
            if (node >= LeafBase)
                break;

            if (ReadBit(stream, bitPosition))
                node += 2;

            bitPosition++;
        }

        // The leaf value is 0x502 + 2 * symbol; sub_10002BFF wants the doubled
        // symbol, which is exactly leaf - 0x502.
        var symbolBytes = node - LeafBase;
        Update(symbolBytes);

        return (ushort)(symbolBytes >> 1);
    }

    /// <summary>sub_10002BFF (0x10002BFF): rebuild first when the root saturated.</summary>
    private static void Update(int symbolBytes)
    {
        if (Weight(Root) == 0x8000)
            Rebuild();

        UpdateInner(symbolBytes);
    }

    /// <summary>sub_10002BC2 (0x10002BC2): odd leaves move up once, then every weight halves.</summary>
    private static void Rebuild()
    {
        for (var symbol = 0; symbol < RebuildSymbols; symbol++)
        {
            var symbolBytes = symbol * 2;
            var node = Leaf(symbolBytes);

            if ((Weight(node) & 1) != 0)
                UpdateInner(symbolBytes);
        }

        for (var node = 0; node < LeafBase; node += 2)
            Weight(node) >>= 1;
    }

    /// <summary>
    /// sub_10002C11 (0x10002C11): bump the weight of a leaf, keep the sibling
    /// order intact (swap with the first heavier neighbour) and climb to the
    /// root, repeating the swap on the way.  This is the LZHUF-style adaptive
    /// Huffman maintenance; the pointer swaps are transcribed from the listing
    /// (the two "if (x &lt; 0x502)" stores write the second child slot of an inner
    /// node, which is stored right after the first one).
    /// </summary>
    private static void UpdateInner(int symbolBytes)
    {
        var node = (int)Leaf(symbolBytes);

        while (true)
        {
            Weight(node)++;

            if (Weight(node) > Weight(node + 2))
            {
                var target = Weight(node) - 1;

                // 0x10002C3C: repe scasw -- scan forward while the weight still
                // equals target - 1, up to the whole table.
                var matched = 0;
                while (matched < 0x282 && Weight(node + 2 + 2 * matched) == target)
                    matched++;

                var other = matched < 0x282 ? node + 2 * matched : node + LeafBase;

                var oldNode = Weight(node);
                var oldOther = Weight(other);
                Weight(other) = oldNode;
                Weight(node) = oldOther;

                var first = Son(node);
                var second = Son(other);

                SetParent(second, node);
                if (second < LeafBase)
                    SetParent(second + 2, node);

                SetParent(first, other);
                if (first < LeafBase)
                    SetParent(first + 2, other);

                SetSon(node, second);
                SetSon(other, first);

                node = other;
            }

            node = Parent(node);
            if (node == 0)
                break;
        }
    }

    // ----------------------------------------------------------------- decode ----

    /// <summary>Upper bound used when a chunk does not declare a sane size.</summary>
    private const uint MaxOutput = 64u * 1024 * 1024;

    /// <summary>
    /// unpak (0x10002B1C).  <paramref name="packed"/> is the MKF chunk whose
    /// first dword holds the decoded size and whose bit stream starts four
    /// bytes in.  Returns the number of bytes written, i.e. dword_1000D560.
    ///
    /// The DLL writes into the caller's buffer without any bound; here the
    /// declared size caps the writes so corrupt input raises
    /// <see cref="InvalidDataException"/> instead of killing the process with an
    /// access violation.  Valid chunks are byte-for-byte unaffected.
    /// </summary>
    public static int Unpak(byte* packed, byte* output)
    {
        if (packed == null || output == null)
            return 0;

        var declared = *(uint*)packed;

        return Unpak(packed, output, declared != 0 && declared <= MaxOutput ? declared : MaxOutput);
    }

    /// <summary>unpak with an explicit decoded-size limit.</summary>
    public static int Unpak(byte* packed, byte* output, uint outputLimit)
    {
        if (packed == null || output == null)
            return 0;

        lock (Gate)
        {
            Reset();

            var stream = packed + 4;
            var written = 0;
            uint bitPosition = 0;

            while (true)
            {
                var symbol = DecodeSymbol(stream, ref bitPosition);

                // or bh, bh: a zero high byte is a literal.
                if ((symbol & 0xFF00) == 0)
                {
                    if ((uint)written >= outputLimit)
                        throw new InvalidDataException("unpak: literal past the declared size.");

                    output[written++] = (byte)symbol;
                    continue;
                }

                var peek = Peek32(stream, bitPosition);
                var index = (byte)(peek & 0xFF);
                var shift = Tables.MatchDistanceShift[index];

                // dh = high six bits table, dl = the low six stream bits:
                // distance = (high &lt;&lt; 6) | ((stream &gt;&gt; shift) &amp; 0x3F).
                var distance = ((uint)Tables.MatchDistanceHigh[index] << 6) | ((peek >> shift) & 0x3F);
                bitPosition += (uint)shift + 6;

                // 0xFFF terminates the stream.
                if (distance == 0xFFF)
                    break;

                var length = symbol - 0xFD;

                if (distance >= (uint)written + 1)
                    throw new InvalidDataException("unpak: match distance reaches before the output start.");

                if ((uint)written + (uint)length > outputLimit)
                    throw new InvalidDataException("unpak: match past the declared size.");

                // rep movsb from "write pointer - 1 - distance", forward, so
                // overlapping copies repeat the pattern just like the original.
                var source = output + written - 1 - distance;
                for (var i = 0; i < length; i++)
                    output[written + i] = source[i];

                written += length;
            }

            return written;
        }
    }
}
