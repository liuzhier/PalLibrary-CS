#nullable disable
using System;

namespace PalLib;

/// <summary>
/// The surface set PALOLD.DLL builds in sub_10001000:
///
///   dword_1000C034  primary surface            320x200 8bpp
///   dword_1000C038  back buffer               320x200 8bpp, DDSD_CAPS|HEIGHT|WIDTH
///   dword_1000C03C  text line scratch surface 320x20  8bpp, color key 0xFF
///   dword_1000C040  palette (DDPCAPS_8BIT|ALLOW256, 256 entries)
///   dword_1000C060  display mode index (0 = 320x200)
///
/// The back buffer is the only surface the game locks and draws into
/// (sub_100028F4); the screen is updated by blitting it 1:1 to the primary
/// (sub_10002944).  Here the primary is likewise a plain 320x200 buffer, and
/// the blit is followed by the SDL3 present.
/// </summary>
internal static class Screen
{
    public const int Width = 320;
    public const int Height = 200;

    /// <summary>320x20 scratch line used by the text renderer.</summary>
    public const int LineHeight = 20;

    /// <summary>The source color key set on the line surface (SetColorKey(8, {0xFF,0xFF})).</summary>
    public const byte LineColorKey = 0xFF;

    public static Surface Primary;   // dword_1000C034
    public static Surface Back;      // dword_1000C038
    public static Surface Line;      // dword_1000C03C

    public static readonly Palette Palette = new();

    /// <summary>dword_1000C060; only mode 0 (320x200) exists in the SDL3 backend.</summary>
    public static int ModeIndex;

    public static bool Initialized => Primary != null;

    /// <summary>SetMode's call to sub_10001000.</summary>
    public static int Create()
    {
        if (Initialized) return -1;

        // The DirectDraw object outlives the surfaces (sub_1000120D only
        // releases the surfaces, PlayAvi rebuilds them), so the SDL window is
        // reused when it is already open.  PlayAvi leaves it at the movie's
        // display mode, hence the resize.
        if (!Display.IsOpen)
        {
            var result = Display.Open(Width, Height);
            if (result != 0) return result;
        }
        else
        {
            Display.FitScreen(Width, Height);
        }

        Primary = new Surface(Width, Height);
        Back = new Surface(Width, Height);
        Line = new Surface(Width, LineHeight);
        Palette.Clear();
        ModeIndex = 0;
        return 0;
    }

    /// <summary>
    /// sub_1000120D: release the three surfaces and the palette.  The
    /// DirectDraw object -- the SDL window here -- survives; PlayAvi uses this
    /// before switching to the movie's display mode.
    /// </summary>
    public static void ReleaseSurfaces()
    {
        Primary?.Dispose();
        Back?.Dispose();
        Line?.Dispose();
        Primary = null;
        Back = null;
        Line = null;

        Palette.Clear();
    }

    /// <summary>ResetMode: sub_1000120D followed by IDirectDraw::Release.</summary>
    public static void Release()
    {
        ReleaseSurfaces();
        Display.Close();
    }

    /// <summary>sub_10002944 with a NULL rectangle: present the whole frame.</summary>
    public static void Present() => Present(0, 0, Width, Height);

    /// <summary>
    /// sub_10002944 with a dirty rectangle.  In the SDL3 backend there is no
    /// display mode 1/2 scaling path: the primary always receives the 1:1 blit
    /// and SDL scales the whole 320x200 texture to the window.
    /// </summary>
    public static void Present(int x, int y, int width, int height)
    {
        if (!Initialized) return;

        // [SAFETY] DrawString hands us 320 - x on the width, which goes negative
        // once the text starts off the right edge; the original simply blitted a
        // nonsense rectangle there.
        if (x < 0)
        {
            width += x;
            x = 0;
        }

        if (y < 0)
        {
            height += y;
            y = 0;
        }

        if (width <= 0 || height <= 0) return;

        Primary.BltFast(Back, x, y, x, y, width, height);
        Display.Present(Primary, Palette);
    }

    /// <summary>
    /// IDirectDraw::WaitForVerticalBlank, called by intpate and by the palette
    /// animation in TimerProc.  SDL3 presents with vsync enabled, so there is
    /// nothing to wait for and no palette to upload: the entry table is read by
    /// the next Display.Present.
    /// </summary>
    public static void WaitForVerticalBlank()
    {
    }

    /// <summary>sub_100028F4: lock the back buffer and return its base pointer.</summary>
    public static IntPtr Lock() => Back.Lock();

    /// <summary>sub_10002924: unlock the back buffer.</summary>
    public static void Unlock() => Back.Unlock();

    /// <summary>
    /// sub_10004130: copy the 320x20 line surface into an off-screen buffer with
    /// 0xFF as the transparent colour.
    ///
    /// The original's third argument is not a coordinate but a byte offset that
    /// is added to the destination, and the row copy length is 320 - x rather
    /// than the surface width; both are reproduced here.
    /// </summary>
    public static unsafe void BlitLineTo(IntPtr dest, int x, int y)
    {
        if (!Initialized) return;

        var count = Width - x;
        if (count <= 0) return;
        if (x < 0)
        {
            // [SAFETY] a negative column would run backwards through the row.
            count += x;
            x = 0;
            if (count <= 0) return;
        }

        var source = Line.Ptr;
        var target = (byte*)dest + y * Width + x;

        for (var row = 0; row < LineHeight; row++)
        {
            for (var i = 0; i < count; i++)
            {
                var pixel = source[i];
                if (pixel != LineColorKey) target[i] = pixel;
            }

            source += Line.Pitch;
            target += Width;
        }
    }
}
