#nullable disable
using System;
using System.Runtime.InteropServices;

namespace PalLib;

/// <summary>
/// The palettized 8bpp buffer behind one IDirectDrawSurface.
///
/// PALOLD.DLL creates three of them (dword_1000C034 primary, dword_1000C038
/// back buffer, dword_1000C03C 320x20 scratch) and never uses the DirectDraw
/// blitter for anything but straight 1:1 copies while the display mode is
/// 320x200 (sub_10002944).  The rendering layer is therefore not reproduced:
/// a surface is just a flat byte buffer with 8bpp pitch, and the only part that
/// goes through SDL3 is the final present.
/// </summary>
internal sealed unsafe class Surface : IDisposable
{
    public readonly int Width;
    public readonly int Height;

    /// <summary>Bytes per row, the value DDSURFACEDESC2.lPitch reports.</summary>
    public readonly int Pitch;

    /// <summary>Base pointer, the value DDSURFACEDESC2.lpSurface reports.</summary>
    public readonly IntPtr Data;

    private int lockCount;

    public Surface(int width, int height)
    {
        Width = width;
        Height = height;
        Pitch = width;                     // 8bpp: 320 pixels = 320 bytes, no padding
        Data = Marshal.AllocHGlobal(Pitch * height);
        Clear();
    }

    public byte* Ptr => (byte*)Data;

    public int ByteCount => Pitch * Height;

    public Span<byte> Bytes => new((void*)Data, ByteCount);

    /// <summary>IDirectDrawSurface::Lock -- the original only ever locks the back buffer.</summary>
    public IntPtr Lock()
    {
        lockCount++;
        return Data;
    }

    /// <summary>IDirectDrawSurface::Unlock.</summary>
    public void Unlock()
    {
        if (lockCount > 0) lockCount--;
    }

    public void Clear() => Bytes.Clear();

    /// <summary>IDirectDrawSurface::BltFast with no source color key (DDBLTFAST_WAIT).</summary>
    public void BltFast(Surface source, int destX, int destY)
    {
        BltFast(source, destX, destY, 0, 0, source.Width, source.Height);
    }

    public void BltFast(Surface source, int destX, int destY, int sourceX, int sourceY, int width, int height)
    {
        // [SAFETY] The original trusts the caller's rectangle; clipping here only
        // prevents leaving the allocation and does not change in-range behaviour.
        var copyWidth = Math.Min(width, Math.Min(Width - destX, source.Width - sourceX));
        var copyHeight = Math.Min(height, Math.Min(Height - destY, source.Height - sourceY));
        if (copyWidth <= 0 || copyHeight <= 0) return;

        var src = source.Ptr + sourceY * source.Pitch + sourceX;
        var dst = Ptr + destY * Pitch + destX;

        for (var row = 0; row < copyHeight; row++)
        {
            Buffer.MemoryCopy(src, dst, copyWidth, copyWidth);
            src += source.Pitch;
            dst += Pitch;
        }
    }

    /// <summary>IDirectDrawSurface::Blt with a source color key (DDBLT_KEYSRC).</summary>
    public void BltKeyed(Surface source, int destX, int destY, byte colorKey)
    {
        for (var y = 0; y < source.Height; y++)
        {
            var dy = destY + y;
            if ((uint)dy >= (uint)Height) continue;

            var srcRow = source.Ptr + y * source.Pitch;
            var dstRow = Ptr + dy * Pitch;

            for (var x = 0; x < source.Width; x++)
            {
                var dx = destX + x;
                if ((uint)dx >= (uint)Width) continue;

                var pixel = srcRow[x];
                if (pixel != colorKey) dstRow[dx] = pixel;
            }
        }
    }

    public void Dispose() => Marshal.FreeHGlobal(Data);
}
