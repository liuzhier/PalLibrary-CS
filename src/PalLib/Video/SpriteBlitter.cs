#nullable disable
using System;

namespace PalLib;

/// <summary>
/// The sprite blitter behind putp (0x10002E29) and the viewport it clips to.
///
/// A sprite is a 16-bit width/height pair followed by a run length encoded
/// bitmap for all rows:
///   byte with bit 7 set  -> skip (byte &amp; 0x7F) destination pixels
///   byte with bit 7 clear-> copy the next (byte &amp; 0x7F) pixels
/// 0xFF is the transparent colour.
///
/// The original decodes one row at a time into word_1000E750 (a 320-pixel line
/// buffer pre-filled with 0xFF) and then lets one of four row routines copy the
/// clipped part into the back buffer:
///
///   0  copy, 0xFF is transparent
///   1  keep the high nibble, add the shade byte to the low nibble (clamped)
///   2  keep the shade's high nibble, subtract the shade's low nibble
///   3  halve the destination's low nibble (translucency)
///
/// Clipping runs against dword_1000E740/E744/E748/E74C (top, bottom, left,
/// right), which putp copies either from the viewport set by vwindow or -- for
/// every mode except 0 -- from the full 320x200 screen.
/// </summary>
internal static unsafe class SpriteBlitter
{
    /// <summary>Line buffer for one decoded sprite row (word_1000E750).</summary>
    private static readonly byte[] Line = new byte[640];

    // dword_1000E730/E734/E738/E73C -- the rect vwindow stores (right/bottom
    // are already exclusive there, the caller passes the last included pixel).
    public static int ViewTop;
    public static int ViewBottom = Screen.Height;
    public static int ViewLeft;
    public static int ViewRight = Screen.Width;

    // dword_1000E740/E744/E748/E74C -- the rect putp actually clips against.
    public static int ClipTop;
    public static int ClipBottom;
    public static int ClipLeft;
    public static int ClipRight;

    private struct DirtyRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public bool Visible;
    }

    /// <summary>
    /// vwindow @ 0x10002D28: store the viewport, turning the inclusive right and
    /// bottom coordinates into exclusive ones.
    /// </summary>
    public static void SetWindow(int left, int top, int right, int bottom)
    {
        ViewLeft = left;
        ViewTop = top;
        ViewRight = right + 1;
        ViewBottom = bottom + 1;
    }

    /// <summary>sub_10002D51: clip rect = the vwindow viewport.</summary>
    private static void RestoreView()
    {
        ClipTop = ViewTop;
        ClipBottom = ViewBottom;
        ClipLeft = ViewLeft;
        ClipRight = ViewRight;
    }

    /// <summary>sub_10002D7A: clip rect = the whole screen.</summary>
    private static void ResetClip()
    {
        ClipTop = 0;
        ClipBottom = Screen.Height;
        ClipLeft = 0;
        ClipRight = Screen.Width;
    }

    /// <summary>
    /// putp @ 0x10002E29.
    ///
    /// Return value: with a caller-supplied destination the original returns
    /// whatever the selected row routine happens to leave in eax (the listing's
    /// <c>result = dword_1000E6F0()</c>), which is an internal artefact and not
    /// a documented result -- vmap is the only caller and ignores it.  Without a
    /// destination it returns sub_10002944's return (0 here).  Both paths return
    /// 0 in this port.
    /// </summary>
    public static int Put(short spriteX, short spriteY, IntPtr sprite, IntPtr dest, int shade, int mode)
    {
        if (!Screen.Initialized) return 0;

        var ownsSurface = dest == IntPtr.Zero;

        if (mode == 0) RestoreView();
        else ResetClip();

        var target = ownsSurface ? (byte*)Screen.Lock() : (byte*)dest;
        var rect = Blit(spriteX, spriteY, (byte*)sprite, target, unchecked((byte)shade), mode);

        if (ownsSurface)
        {
            Screen.Unlock();

            if (rect.Visible)
                Screen.Present(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        }

        return 0;
    }

    private static DirtyRect Blit(short spriteX, short spriteY, byte* sprite, byte* dest, byte shade, int mode)
    {
        var result = default(DirtyRect);

        var src = sprite;

        // lodsd: width in the low word, height in the high word.
        var header = *(uint*)src;
        src += 4;

        var fullWidth = (int)(header & 0xFFFF);   // dword_1000E710
        var width = fullWidth;                    // dword_1000E70C
        var rows = (int)(header >> 16);           // dword_1000E714

        var y = (int)spriteY;                     // arg_4

        if (y < ClipTop)
        {
            if (y + rows <= ClipTop) return result;

            var skip = ClipTop - y;
            rows -= skip;

            // Walk the run stream far enough to skip skip * width pixels.  The
            // original uses a do/while with an unsigned comparison, so an
            // overshooting run ends the loop.
            var pixels = unchecked((uint)(skip * fullWidth));
            do
            {
                var b = *src++;
                var count = b & 0x7F;

                if ((b & 0x80) == 0) src += count;

                if (pixels <= (uint)count) break;
                pixels -= (uint)count;
            }
            while (true);

            y = ClipTop;
        }

        // dword_1000E720 -- first visible row.
        var overflowY = y + rows - ClipBottom;
        if (overflowY > 0)
        {
            rows -= overflowY;
            if (rows <= 0) return result;
        }

        result.Top = y;
        result.Bottom = y + rows;

        dest += y * Screen.Width;

        // dword_1000E718 -- how far into the line buffer the row starts.
        var xSkip = 0;
        var x = (int)spriteX;                     // arg_0

        if (x < ClipLeft)
        {
            if (x + width <= ClipLeft) return result;

            xSkip = ClipLeft - x;
            width -= xSkip;
            x = ClipLeft;
        }

        // dword_1000E71C -- first visible column.
        var overflowX = x + width - ClipRight;
        if (overflowX > 0)
        {
            width -= overflowX;
            if (width <= 0) return result;
        }

        result.Left = x;
        result.Right = x + width;
        result.Visible = true;

        dest += x;

        fixed (byte* line = Line)
        {
            for (var row = 0; row < rows; row++)
            {
                var rowDest = dest;

                // rep stosd 0FFFFFFFFh: (width + 3) / 4 dwords of transparent.
                var fillBytes = Math.Min((fullWidth + 3) & ~3, Line.Length);
                new Span<uint>(line, fillBytes >> 2).Fill(0xFFFFFFFFu);

                // Decode the whole (unclipped) row into the line buffer.
                var lineDest = line;
                var left = fullWidth;

                while (true)
                {
                    var b = *src++;
                    var count = b & 0x7F;

                    // [SAFETY] stops a corrupt run from leaving the line buffer;
                    // the original would spill into the neighbouring globals.
                    var room = Line.Length - (int)(lineDest - line);
                    if (count > room) count = room;

                    if ((b & 0x80) != 0)
                    {
                        lineDest += count;
                    }
                    else
                    {
                        Buffer.MemoryCopy(src, lineDest, count, count);
                        src += count;
                        lineDest += count;
                    }

                    if (left <= count) break;
                    left -= count;
                }

                DrawRow(mode, rowDest, line + xSkip, width, shade);

                dest += Screen.Width;
            }
        }

        return result;
    }

    /// <summary>The four row routines selected by off_1000E6F4.</summary>
    private static void DrawRow(int mode, byte* dest, byte* src, int width, byte shade)
    {
        switch (mode)
        {
            case 1:
            {
                // mode 1: high nibble kept, low nibble += shade.
                for (var i = 0; i < width; i++)
                {
                    var pixel = src[i];
                    if (pixel == 0xFF) continue;

                    var low = (sbyte)unchecked((byte)((pixel & 0x0F) + shade));

                    if (low < 0) low = 0;
                    else if (low > 0x0F) low = 0x0F;

                    dest[i] = (byte)((pixel & 0xF0) | (byte)low);
                }

                break;
            }

            case 2:
            {
                // mode 2: shade's high nibble, low nibble -= shade's low nibble.
                var high = (byte)(shade & 0xF0);
                var lowShade = shade & 0x0F;

                for (var i = 0; i < width; i++)
                {
                    var pixel = src[i];
                    if (pixel == 0xFF) continue;

                    var low = pixel & 0x0F;
                    dest[i] = low > lowShade ? (byte)(high | (low - lowShade)) : (byte)0;
                }

                break;
            }

            case 3:
            {
                // mode 3: halve the destination's low nibble.
                for (var i = 0; i < width; i++)
                {
                    if (src[i] == 0xFF) continue;

                    var pixel = dest[i];
                    dest[i] = (byte)((pixel & 0xF0) | ((pixel & 0x0F) >> 1));
                }

                break;
            }

            default:
            {
                // mode 0 (and anything the original would have read past the
                // four entry table): copy with 0xFF transparency.
                for (var i = 0; i < width; i++)
                {
                    var pixel = src[i];
                    if (pixel != 0xFF) dest[i] = pixel;
                }

                break;
            }
        }
    }
}
