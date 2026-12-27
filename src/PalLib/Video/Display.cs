#nullable disable
using System;
using System.Runtime.InteropServices;
using SDL3;

namespace PalLib;

/// <summary>
/// 【作用】SDL3 呈现后端，替代 PALOLD.DLL 的 DirectDraw 半部。
/// 保留游戏 320×200 调色板缓冲，每帧上传到 XRGB8888 流式纹理；绘制逻辑不变，仅最终上屏路径为新实现。
/// </summary>
internal static unsafe class Display
{
    private const int DefaultScale = 2;

    private static IntPtr window;
    private static IntPtr renderer;
    private static IntPtr texture;

    private static byte[] frame;
    private static int frameWidth;
    private static int frameHeight;

    /// <summary>【作用】Open 启动的子系统集合；Close 只关闭这些，不影响音频设备。</summary>
    private const SDL.InitFlags WindowFlags = SDL.InitFlags.Video | SDL.InitFlags.Events;

    public static bool IsOpen => window != IntPtr.Zero;

    /// <summary>
    /// 【作用】原生窗口句柄，供 MCI AVI（window avi handle）使用；未打开或无 Win32 窗口时为 0。
    /// </summary>
    /// <value>【返回值】HWND；不可用时为 <see cref="IntPtr.Zero"/>。</value>
    public static IntPtr WindowHandle
    {
        get
        {
            if (window == IntPtr.Zero) return IntPtr.Zero;

            var properties = SDL.GetWindowProperties(window);
            if (properties == 0) return IntPtr.Zero;

            return SDL.GetPointerProperty(properties, "SDL.window.win32.hwnd", IntPtr.Zero);
        }
    }

    /// <summary>【作用】用户关闭窗口时置位；游戏循环轮询此标志。</summary>
    public static bool CloseRequested;

    public static int Width => frameWidth;
    public static int Height => frameHeight;

    /// <summary>
    /// 【作用】对应 SetMode 的建窗链（DirectDrawCreate + 协作级 + 显示模式）。
    /// </summary>
    /// <param name="width">逻辑宽（通常 320）。</param>
    /// <param name="height">逻辑高（通常 200）。</param>
    /// <returns>【返回值】0 成功；-1 已打开；其它负值为 SDL 错误。</returns>
    public static int Open(int width, int height)
    {
        if (IsOpen) return -1;

        if (!SDL.InitSubSystem(WindowFlags))
            return -2;

        window = SDL.CreateWindow("PAL98", width * DefaultScale, height * DefaultScale, 0);
        if (window == IntPtr.Zero)
        {
            SDL.QuitSubSystem(WindowFlags);
            return -3;
        }

        renderer = SDL.CreateRenderer(window, null);
        if (renderer == IntPtr.Zero)
        {
            SDL.DestroyWindow(window);
            window = IntPtr.Zero;
            SDL.QuitSubSystem(WindowFlags);
            return -4;
        }

        // No vsync: the game paces itself with its own 10 ms timer (wtime/delay1),
        // and a blocking swap deadlocks when the window is not on an actively
        // composited display (remote session, occluded window).
        SDL.SetRenderVSync(renderer, 0);

        texture = SDL.CreateTexture(renderer, SDL.PixelFormat.XRGB8888, SDL.TextureAccess.Streaming, width, height);
        if (texture == IntPtr.Zero)
        {
            SDL.DestroyRenderer(renderer);
            SDL.DestroyWindow(window);
            renderer = IntPtr.Zero;
            window = IntPtr.Zero;
            SDL.QuitSubSystem(WindowFlags);
            return -5;
        }

        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Nearest);
        SDL.SetRenderDrawColor(renderer, 0, 0, 0, 255);

        frameWidth = width;
        frameHeight = height;
        frame = new byte[width * height * 4];
        CloseRequested = false;
        return 0;
    }

    /// <summary>
    /// IDirectDraw::SetDisplayMode as far as the AVI player needs it: the
    /// destination rectangle handed to MCI is measured in client pixels, so the
    /// mode is realised by resizing the SDL window to exactly that many pixels.
    /// Returns 0 on success and -1 when there is no window, mirroring the
    /// HRESULT the original branches on.
    /// </summary>
    public static int SetDisplayMode(int width, int height)
    {
        if (!IsOpen) return -1;

        return SDL.SetWindowSize(window, width, height) ? 0 : -1;
    }

    /// <summary>Put the window back to the game's scaled 320x200 size.</summary>
    public static void FitScreen(int width, int height)
    {
        if (!IsOpen) return;

        SDL.SetWindowSize(window, width * DefaultScale, height * DefaultScale);
    }

    public static void Close()
    {
        if (texture != IntPtr.Zero) SDL.DestroyTexture(texture);
        if (renderer != IntPtr.Zero) SDL.DestroyRenderer(renderer);
        if (window != IntPtr.Zero) SDL.DestroyWindow(window);

        texture = IntPtr.Zero;
        renderer = IntPtr.Zero;
        window = IntPtr.Zero;
        frame = null;

        SDL.QuitSubSystem(WindowFlags);
    }

    /// <summary>Upload the whole 8bpp surface through the palette and show it.</summary>
    public static void Present(Surface surface, Palette palette)
    {
        if (!IsOpen) return;

        PumpEvents();
        if (CloseRequested) return;

        var pixels = surface.Ptr;
        var entries = palette.Entries;

        fixed (byte* dstBase = frame)
        {
            var dst = (uint*)dstBase;
            var count = surface.Width * surface.Height;

            for (var i = 0; i < count; i++)
            {
                var e = pixels[i] * 4;
                dst[i] = 0xFF000000u
                         | ((uint)entries[e + 0] << 16)
                         | ((uint)entries[e + 1] << 8)
                         | entries[e + 2];
            }
        }

        SDL.UpdateTexture(texture, IntPtr.Zero, frame, frameWidth * 4);
        SDL.RenderClear(renderer);
        SDL.RenderTexture(renderer, texture, IntPtr.Zero, IntPtr.Zero);
        SDL.RenderPresent(renderer);
    }

    /// <summary>
    /// Pump the SDL event queue.  PAL.EXE's DoEvents no longer exists, so this is
    /// the equivalent: close requests stop the loop, key events are handed to the
    /// input layer (added with CKey/ReadKey).
    /// </summary>
    public static void PumpEvents()
    {
        if (!IsOpen) return;

        while (SDL.PollEvent(out var e))
        {
            switch ((SDL.EventType)e.Type)
            {
                case SDL.EventType.Quit:
                case SDL.EventType.WindowCloseRequested:
                    CloseRequested = true;
                    break;
            }
        }
    }
}
