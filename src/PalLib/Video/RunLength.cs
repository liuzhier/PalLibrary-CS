#nullable disable
using System;

namespace PalLib;

/// <summary>
/// The byte-oriented raster helpers exported by PALOLD.DLL that PAL_CS_PORT
/// drives directly: the run-length command stream (rngput), the chunk-list
/// blits (nipwa/nipwb), the ripple offset tables (rripa/rripafreeze) and the
/// two palette-walk helpers (adpic/adpic0) plus getbin.
///
/// Everything here works on the 320x200 8bpp buffer; the original's "lock the
/// back buffer" (sub_100028F4) and "unlock + present" (sub_10002924/44) calls
/// are kept at the same places.
/// </summary>
public static unsafe partial class PalApi
{
    // ------------------------------------------------------------ rngput ----

    /// <summary>
    /// 【作用】rngput @ 0x1000404F.  Decodes a run-length command stream straight into
    /// the back buffer.  Command layout is documented in docs/SEMANTICS.md §4.
    /// ///
    /// The original stops on 0x00/0x13 (unlock + present whole screen); 0x01
    /// and 0x05 are no-ops.  All other command lengths are as in the listing.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static int rngput(IntPtr stream)
    {
        if (!Screen.Initialized) return 0;

        var src = (byte*)stream;
        var dest = (byte*)Screen.Lock();
        var end = dest + Screen.Back.ByteCount;

        // [SAFETY] the original trusts the stream completely; clamping only
        // keeps a corrupt stream inside the allocation.
        void WriteWord(ushort value)
        {
            if (dest + 2 <= end) *(ushort*)dest = value;
            dest += 2;
        }

        while (true)
        {
            var command = *src++;

            switch (command)
            {
                case 0x00:
                case 0x13:
                    Screen.Unlock();
                    Screen.Present();
                    return 0;

                case 0x01:
                case 0x05:
                    continue;

                case 0x02:
                    // The original walks a WORD pointer (++v2), so every skip and
                    // every written word moves two bytes.
                    dest += 2;
                    break;

                case 0x03:
                    dest += 2 * (*src++ + 1);
                    break;

                case 0x04:
                    dest += 2 * (*(ushort*)src + 1);
                    src += 2;
                    break;

                case 0x06:
                    WriteWord(*(ushort*)src);
                    src += 2;
                    break;

                case 0x07:
                case 0x08:
                case 0x09:
                case 0x0A:
                {
                    var words = command - 5;   // 2, 3, 4, 5 words
                    for (var i = 0; i < words; i++)
                    {
                        WriteWord(*(ushort*)src);
                        src += 2;
                    }

                    break;
                }

                case 0x0B:
                {
                    var count = *src++ + 1;
                    for (var i = 0; i < count; i++)
                    {
                        WriteWord(*(ushort*)src);
                        src += 2;
                    }

                    break;
                }

                case 0x0C:
                {
                    var count = *(ushort*)src + 1;
                    src += 2;
                    for (var i = 0; i < count; i++)
                    {
                        WriteWord(*(ushort*)src);
                        src += 2;
                    }

                    break;
                }

                case 0x0D:
                case 0x0E:
                case 0x0F:
                case 0x10:
                {
                    var value = *(ushort*)src;
                    src += 2;

                    // The listing writes the first word at v2, then the same
                    // value again at v2+1 (0x0D) ... up to v2+4 (0x10), so the
                    // counts are 2,3,4,5 -- not 1..4.
                    var count = command - 0x0B;
                    for (var i = 0; i < count; i++) WriteWord(value);
                    break;
                }

                case 0x11:
                {
                    var count = *src++ + 1;
                    var value = *(ushort*)src;
                    src += 2;
                    for (var i = 0; i < count; i++) WriteWord(value);
                    break;
                }

                case 0x12:
                {
                    var count = *(ushort*)src + 1;
                    src += 2;
                    var value = *(ushort*)src;
                    src += 2;
                    for (var i = 0; i < count; i++) WriteWord(value);
                    break;
                }

                default:
                    // The original's switch has no default: an unknown command
                    // falls through and the loop reads the next byte.
                    break;
            }
        }
    }

    // ------------------------------------------------------- chunk blits ----

    /// <summary>dword_1000E72C -- target buffer override set by nipwseg.</summary>
    private static IntPtr explicitTarget;

    /// <summary>nipwseg @ 0x10003E09: 0 means "draw into the back buffer".</summary>
    public static int nipwseg(IntPtr buffer)
    {
        explicitTarget = buffer;
        return 0;
    }

    /// <summary>One 10-byte chunk descriptor: {u16 length, u32 data, u32 next}.</summary>
    private readonly struct Chunk
    {
        public readonly ushort Length;
        public readonly byte* Data;
        public readonly IntPtr Next;

        public Chunk(IntPtr node)
        {
            var p = (byte*)node;
            Length = *(ushort*)p;
            Data = *(byte**)(p + 8);
            Next = *(IntPtr*)(p + 16);
        }
    }

    /// <summary>
    /// 【作用】nipwa @ 0x10003907: lay a chunk list out as consecutive rows starting at
    /// row <paramref name="top"/>.  The aligned-copy tail in the listing is
    /// just rep movsd; the semantic is a flat memcpy across the whole region.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static int nipwa(ushort top, ushort rows, IntPtr nodeList)
    {
        if (!Screen.Initialized) return 0;

        var owned = explicitTarget == IntPtr.Zero;
        var target = owned ? (byte*)Screen.Lock() : (byte*)explicitTarget;

        var dest = target + Screen.Width * top;
        var end = dest + Screen.Width * rows;

        // The original copies each chunk in full and only tests the region end
        // between chunks, so a chunk that runs past the region keeps writing
        // into the rows below.  [SAFETY] only the end of the frame is a limit.
        var frameEnd = target + Screen.Back.ByteCount;

        var node = nodeList;
        while (dest < end)
        {
            if (node == IntPtr.Zero) break;   // [SAFETY] the original just faults

            var chunk = new Chunk(node);
            var available = (int)(frameEnd - dest);
            var length = Math.Min((int)chunk.Length, available);
            Buffer.MemoryCopy(chunk.Data, dest, available, length);
            dest += chunk.Length;
            node = chunk.Next;
        }

        // sub_10003DC7 runs on both paths.  Its argument reaches it in edi; the
        // copies it makes are anchored at +63680 and +64000, i.e. the frame
        // base, so the buffer start -- not the region start -- is passed.
        Ripple.WrapRows(target);

        if (!owned)
        {
            // Explicit target: no lock to release and no present.
            return 0;
        }

        Screen.Unlock();
        Screen.Present(0, top, Screen.Width, rows);
        return 0;
    }

    /// <summary>
    /// 【作用】nipwb @ 0x10003D28: same chunk walk, but every byte gets the lighten
    /// pass on its low nibble while the high nibble is carried in the upper
    /// half of a word:
    /// ///
    /// <code>
    /// w = ((pixel &amp; 0xF0) &lt;&lt; 8) | (pixel &amp; 0x0F);
    /// w = (w &amp; 0xFF00) | (byte)(shade + (w &amp; 0xFF));   // byte add
    /// if (carry)              w = (w &amp; 0xFF00);          // low byte cleared
    /// else if ((sbyte)w &gt; 15) w = 0x000F;                 // clamp wipes both
    /// out = (w &gt;&gt; 8) | (w &amp; 0xFF);
    /// </code>
    /// ///
    /// The clamp branch is the one that surprises: assigning 0x0F to the whole
    /// word also throws the preserved high nibble away, so a lit pixel whose
    /// low nibble would exceed 15 comes out as plain 0x0F, not 0xFF.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static int nipwb(IntPtr buffer, int shade, ushort rows, IntPtr nodeList)
    {
        if (!Screen.Initialized) return 0;

        var owned = explicitTarget == IntPtr.Zero;

        // dword_1000E72C wins over the pointer the caller passes in: the
        // in-parameter is only stored to dword_1000E728.
        var basePtr = owned ? (byte*)Screen.Lock() : (byte*)explicitTarget;

        var dest = basePtr;
        var end = basePtr + Screen.Width * rows;
        var light = unchecked((byte)shade);

        var node = nodeList;
        do
        {
            if (node == IntPtr.Zero) break;

            var chunk = new Chunk(node);
            var count = chunk.Length;
            var data = chunk.Data;

            for (var i = 0; i < count && dest < end; i++)
            {
                var pixel = *data++;

                var word = (ushort)(((pixel & 0xF0) << 8) | (pixel & 0x0F));
                var sum = (int)light + (word & 0xFF);

                word = (ushort)((word & 0xFF00) | (byte)sum);

                if (sum > 0xFF) word = (ushort)(word & 0xFF00);
                else if ((sbyte)(byte)word > 15) word = 0x000F;

                *dest++ = (byte)(((word >> 8) & 0xFF) | (word & 0xFF));
            }

            node = chunk.Next;
        }
        while (dest < end);

        // sub_10003DC7, same frame-anchored wrap as nipwa.
        Ripple.WrapRows(basePtr);

        if (!owned) return 0;

        Screen.Unlock();

        // The listing presents (0, 0, 320, dword_1000E728), where E728 holds
        // the caller's buffer pointer -- not a rectangle.  DirectDraw clipped
        // that to the surface, i.e. the whole frame; SDL presents the whole
        // texture anyway, so only the visible rows are named here.
        Screen.Present(0, 0, Screen.Width, rows);
        return 0;
    }

    // ------------------------------------------------------------ ripple ----

    /// <summary>
    /// Ripple state: word_1000E750/E770 (the 16-entry sine-ish tables),
    /// dword_1000E89B (phase), word_1000E89F (enabled), word_1000E8A1/E8A3
    /// (top/bottom wrap amounts consumed by sub_10003DC7).
    /// </summary>
    internal static class Ripple
    {
        public static readonly short[] Offset = new short[16];
        public static readonly short[] Negative = new short[16];

        public static int Phase;
        public static bool Enabled;
        public static short WrapTop;
        public static short WrapBottom;

        public static void Freeze()
        {
            if (!Enabled) return;
            Phase = (Phase - 2) & 0x3E;
        }

        /// <summary>sub_10003DC7: repeat the neighbour row into the exposed edge.</summary>
        public static void WrapRows(byte* region)
        {
            if (!Enabled) return;

            if (WrapTop < 0)
            {
                var count = -WrapTop;
                Buffer.MemoryCopy(region + Screen.Width + WrapTop, region, count, count);
            }

            if (WrapBottom > 0)
            {
                Buffer.MemoryCopy(region + Screen.Width * (Screen.Height - 1),
                                  region + Screen.Width * Screen.Height - WrapBottom,
                                  WrapBottom, WrapBottom);
            }
        }
    }

    /// <summary>
    /// 【作用】rripa @ 0x10003E18: rebuild the 16-step ripple table with amplitude
    /// <paramref name="amplitude"/>, then shift the data pointer of every row
    /// node in the list by the table entry for that row, accumulating the
    /// 320-pixel row width.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static int rripa(ushort rows, byte amplitude, IntPtr rowList)
    {
        var step = 60;
        var accumulator = 0;

        for (var i = 0; i < 16; i++)
        {
            var value = (short)((amplitude * accumulator) >> 8);
            Ripple.Offset[i] = value;
            Ripple.Negative[i] = (short)-value;

            accumulator = (short)(accumulator + step);
            step -= 8;
        }

        var phase = Ripple.Phase;
        Ripple.WrapTop = Ripple.Offset[(phase & 0x3E) >> 1];

        var remaining = (int)rows;
        var node = rowList;
        short last = 0;

        while (remaining-- > 0)
        {
            var width = 320;

            do
            {
                if (node == IntPtr.Zero) break;

                var p = (byte*)node;
                last = Ripple.Offset[(phase & 0x3E) >> 1];
                *(int*)(p + 2) += last;               // node->data += offset

                var length = *(ushort*)p;
                width -= length;
                node = *(IntPtr*)(p + 6);
            }
            while (width > 0);

            phase = (phase + 2) & 0x3E;
        }

        Ripple.WrapBottom = last;
        Ripple.Phase = (Ripple.Phase + 2) & 0x3E;
        Ripple.Enabled = true;
        return last;
    }

    /// <summary>rripafreeze @ 0x10003EAD.</summary>
    public static void rripafreeze() => Ripple.Freeze();

    // ------------------------------------------------------ palette walks ----

    /// <summary>
    /// 【作用】adpic @ 0x10003F8D: for <paramref name="count"/> steps with a 6-byte
    /// stride, move dest[offset] one step towards src[offset] (this is the
    /// "approach" used by the dissolve animations; see cvpate for the
    /// 768-byte palette form).
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short adpic(IntPtr destPtr, IntPtr srcPtr, ushort count, int offset)
    {
        var dest = (byte*)destPtr + offset;
        var src = (byte*)srcPtr + offset;

        short result = 0;
        for (var i = 0; i < count; i++)
        {
            var d = *dest;
            var s = *src;

            result = (short)(sbyte)(byte)(d - s);

            var step = (sbyte)(byte)(s - d) >> 7;      // 0 or -1
            var carry = (byte)(result >> 8);           // 0x00 or 0xFF
            *dest = (byte)(step + d - carry);

            dest += 6;
            src += 6;
        }

        return result;
    }

    /// <summary>
    /// 【作用】adpic0 @ 0x10003F54: merge the low nibble of dest[offset] with the high
    /// nibble of src[offset] across <paramref name="count"/> 6-byte steps.
    /// ///
    /// The listing is `ax = d&lt;&lt;8 | s; ax &amp;= 0x0FF0; al |= ah; [d] = al`,
    /// and the value left in ax -- which is what the export returns -- is the
    /// one *after* the merge, so the low byte is the merged nibble pair.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short adpic0(IntPtr destPtr, IntPtr srcPtr, ushort count, int offset)
    {
        var dest = (byte*)destPtr + offset;
        var src = (byte*)srcPtr + offset;

        short result = 0;
        for (var i = 0; i < count; i++)
        {
            var ax = ((*dest & 0x0F) << 8) | (*src & 0xF0);   // and ax, 0x0FF0
            var merged = (byte)((ax >> 8) | (ax & 0xFF));     // or al, ah
            *dest = merged;
            result = (short)((ax & 0xFF00) | merged);

            dest += 6;
            src += 6;
        }

        return result;
    }

    /// <summary>getbin @ 0x10003081: *out = (value >> bit) &amp; 1.</summary>
    public static IntPtr getbin(IntPtr output, ushort value, int bit)
    {
        *(ushort*)output = (ushort)((value >> bit) & 1);
        return output;
    }
}
