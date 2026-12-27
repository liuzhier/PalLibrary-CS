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
    /// 【作用】解码 RLE 命令流并写入后缓冲（rngput @ 0x1000404F）。0x00/0x13 结束并 Present；0x01/0x05 为空操作。
    /// </summary>
    /// <param name="stream">RLE 命令流指针。</param>
    /// <returns>【返回值】屏幕未初始化时为 0；否则按原版路径返回（通常 0）。</returns>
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
    /// <summary>
    /// 【作用】设置后续 chunk blit 的目标缓冲覆盖（nipwseg @ 0x10003E09）。0 表示画到后缓冲。
    /// </summary>
    /// <param name="buffer">目标缓冲指针；IntPtr.Zero 表示后缓冲。</param>
    /// <returns>【返回值】恒为 0。</returns>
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
    /// 【作用】将 chunk 链表按连续行铺到后缓冲（nipwa @ 0x10003907），从 top 行起。
    /// </summary>
    /// <param name="top">起始行。</param>
    /// <param name="rows">行数。</param>
    /// <param name="nodeList">chunk 链表头（10 字节节点）。</param>
    /// <returns>【返回值】屏幕未初始化时为 0。</returns>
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
    /// 【作用】同 nipwa 的 chunk 遍历，但对每个字节做加亮处理（nipwb @ 0x10003D28）。
    /// </summary>
    /// <param name="buffer">目标覆盖（可 0）。</param>
    /// <param name="shade">加亮量。</param>
    /// <param name="rows">行数。</param>
    /// <param name="nodeList">chunk 链表头。</param>
    /// <returns>【返回值】屏幕未初始化时为 0。</returns>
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
    /// 【作用】按振幅重建 16 步水波偏移表（rripa @ 0x10003E18）。
    /// </summary>
    /// <param name="rows">参与行数。</param>
    /// <param name="amplitude">振幅。</param>
    /// <param name="rowList">行指针表。</param>
    /// <returns>【返回值】原版约定返回值（通常 0）。</returns>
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
    /// <summary>
    /// 【作用】冻结水波相位（rripafreeze），停止偏移表动画。
    /// </summary>
    public static void rripafreeze() => Ripple.Freeze();

    // ------------------------------------------------------ palette walks ----

    /// <summary>
    /// 【作用】按 6 字节步进混合调色板通道（adpic @ 0x10003F8D）。
    /// </summary>
    /// <param name="destPtr">目标表。</param>
    /// <param name="srcPtr">源表。</param>
    /// <param name="count">步数。</param>
    /// <param name="offset">字节偏移。</param>
    /// <returns>【返回值】最后一次写入相关的 short 结果。</returns>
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
    /// 【作用】合并 dest 低半字节与 src 高半字节（adpic0 @ 0x10003F54）。
    /// </summary>
    /// <param name="destPtr">目标。</param>
    /// <param name="srcPtr">源。</param>
    /// <param name="count">步数。</param>
    /// <param name="offset">偏移。</param>
    /// <returns>【返回值】最后合并结果。</returns>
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
    /// <summary>
    /// 【作用】取 value 的第 bit 位写入 *output（getbin @ 0x10003081）。
    /// </summary>
    /// <param name="output">接收 0/1 的 ushort 指针。</param>
    /// <param name="value">源值。</param>
    /// <param name="bit">位下标。</param>
    /// <returns>【返回值】返回 output 指针本身。</returns>
    public static IntPtr getbin(IntPtr output, ushort value, int bit)
    {
        *(ushort*)output = (ushort)((value >> bit) & 1);
        return output;
    }
}
