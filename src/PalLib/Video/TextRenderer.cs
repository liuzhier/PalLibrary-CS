#nullable disable
using System;
using System.Runtime.InteropServices;

namespace PalLib;

/// <summary>
/// The text path behind DrawString (0x1000262E).
///
/// sub_10001000 creates the 320x20 scratch surface (dword_1000C03C), gives it
/// the colour key 0xFF and builds one GDI font for the whole process:
///
///   CreateFontA(-16, 0, 0, 0, 400, 0, 0, 0, 0, 0, 0, 0, 0, "Simsun")
///
/// DrawString then locks that surface, memsets 6400 bytes to 0xFF, takes its DC,
/// selects the font, sets a transparent background and draws the string twice:
/// black at (1,1) for the drop shadow (only when the shadow flag is 0) and white
/// at (0,0) for the body.  A second pass walks the 6400 bytes and replaces every
/// pixel that is neither 0 (the shadow) nor 0xFF (the key) with the caller's
/// colour, so what survives is a two-tone mask.
///
/// Reproducing that with GDI is the only way to keep the original's glyphs: the
/// font lives in the system, not in the binary.  The surface colour depth is
/// raised from 8bpp to 32bpp here because an 8bpp surface would send the white
/// text through the game palette; the original worked around that by forcing
/// palette entry 1 to white for the duration of the call.  The mask semantics
/// stay the same: untouched -> 0xFF, shadow -> 0, glyph -> caller's colour.
/// </summary>
internal static unsafe class TextRenderer
{
    private const int Width = 320;
    private const int Height = 20;

    /// <summary>Never produced by the black/white text passes, so it marks "untouched".</summary>
    private const uint Background = 0x00FF00FF;

    private static IntPtr dc;
    private static IntPtr bitmap;
    private static IntPtr font;
    private static IntPtr bits;

    /// <summary>
    /// Create the DC/font/DIB once, mirroring the process-wide font handle the
    /// original creates while setting up the surfaces.
    /// </summary>
    private static void EnsureCreated()
    {
        if (dc != IntPtr.Zero) return;

        dc = CreateCompatibleDC(IntPtr.Zero);

        var header = new BitmapInfoHeader
        {
            Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
            Width = Width,
            Height = -Height,          // top-down: row 0 is the first scan line
            Planes = 1,
            BitCount = 32,
            Compression = 0,           // BI_RGB
        };

        var info = new BitmapInfo { Header = header };
        bitmap = CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
        SelectObject(dc, bitmap);

        // The exact CreateFontA call from sub_10001000: height -16, weight 400,
        // every attribute off, ANSI charset, face "Simsun".
        font = CreateFontA(-16, 0, 0, 0, 400, 0, 0, 0, 0, 0, 0, 0, 0, "Simsun");
        SelectObject(dc, font);

        SetBkMode(dc, 1);              // TRANSPARENT
    }

    /// <summary>
    /// Render <paramref name="text"/> (an ANSI byte string, as the original
    /// passed straight to TextOutA) into the line surface with the given colour
    /// substituted for the glyph pixels.
    /// </summary>
    public static void Draw(IntPtr text, bool shadow, byte color)
    {
        if (!Screen.Initialized) return;

        EnsureCreated();

        var pixels = (uint*)bits;
        for (var i = 0; i < Width * Height; i++)
            pixels[i] = Background;

        var length = Measure(text);
        if (length > 0)
        {
            if (shadow)
            {
                // 0x100026BB: only when arg_C == 0.
                SetTextColor(dc, 0x000000);
                TextOutA(dc, 1, 1, text, length);
            }

            SetTextColor(dc, 0xFFFFFF);
            TextOutA(dc, 0, 0, text, length);
        }

        var line = Screen.Line.Ptr;

        for (var i = 0; i < Width * Height; i++)
        {
            var rgb = pixels[i] & 0x00FFFFFF;

            if (rgb == Background)
                line[i] = Screen.LineColorKey;   // untouched
            else if (rgb == 0)
                line[i] = 0;                     // the black shadow survives as index 0
            else
                line[i] = color;
        }
    }

    /// <summary>_strlen of the ANSI string; the original had no bound either.</summary>
    private static int Measure(IntPtr text)
    {
        if (text == IntPtr.Zero) return 0;

        var p = (byte*)text;
        var length = 0;
        while (length < 4096 && p[length] != 0) length++;
        return length;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public uint Colors;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfo pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll", CharSet = CharSet.Ansi, EntryPoint = "CreateFontA")]
    private static extern IntPtr CreateFontA(int height, int width, int escapement, int orientation, int weight,
        uint italic, uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision,
        uint quality, uint pitchAndFamily, string faceName);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(IntPtr hdc, int mode);

    [DllImport("gdi32.dll")]
    private static extern uint SetTextColor(IntPtr hdc, uint color);

    [DllImport("gdi32.dll", EntryPoint = "TextOutA")]
    private static extern int TextOutA(IntPtr hdc, int x, int y, IntPtr text, int length);
}
