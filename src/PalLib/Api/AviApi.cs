#nullable disable
using System;
using System.IO;
using SDL3;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的 AVI 与 CD 音轨入口。
/// PlayAvi 本身不绘制影片：将文件名与目标矩形交给 MCI avivideo 驱动，再泵送消息队列直至播放结束。
/// MCI 为系统服务，保持原样；仅 DirectDraw 部分（SetDisplayMode 阶梯、影片前后表面释放/重建）
/// 翻译为 SDL3 后端（见 <see cref="Display"/>）。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// The eight SetDisplayMode attempts at the top of PlayAvi, in order:
    /// 320x200, 320x240, 640x400, 640x480 at 16bpp, then the same four at 8bpp.
    /// The last four fields are the "put avi destination at x y w h" values that
    /// are live when that attempt is made (v20, v18, v15, v6 in the listing).
    /// </summary>
    private static readonly (int Width, int Height, int Bits, int X, int Y, int W, int H)[] AviModes =
    {
        (320, 200, 16, 16, 10, 288, 180),
        (320, 240, 16, 16, 30, 288, 180),
        (640, 400, 16, 32, 20, 576, 360),
        (640, 480, 16, 32, 60, 576, 360),
        (320, 200, 8, 16, 10, 288, 180),
        (320, 240, 8, 16, 30, 288, 180),
        (640, 400, 8, 32, 20, 576, 360),
        (640, 480, 8, 32, 60, 576, 360),
    };

    /// <summary>
    /// Destination @ 0x1000C064: the drive root MCI paths are built from.  The
    /// original keeps a one-byte drive letter that follows a literal "A:\\"
    /// copy, i.e. a mutable "X:\\" prefix; the empty string means "not scanned
    /// yet" (the listing tests the first byte for zero).
    /// </summary>
    private static string cdRoot = string.Empty;

    /// <summary>
    /// 【作用】初始化 CD-ROM / CD 音轨设备（InitCD @ 0x10001B6D）。
    /// 扫描 A:～Z: 找第一个 DRIVE_CDROM，探测 "&lt;root&gt;1.avi"；缺失返回 1；
    /// 否则 open cdaudio alias cdtrack 并 set time format tmsf。
    /// 非 Windows 平台直接返回 1（无 MCI）。
    /// </summary>
    /// <returns>
    /// 【返回值】0 成功；1 无 CD-ROM 或缺少 1.avi / 非 Windows。
    /// </returns>
    public static int InitCD()
    {
        // MCI's cdaudio device only exists on Windows, as does the original
        // DLL; report the same failure a missing drive would.
        if (!OperatingSystem.IsWindows()) return 1;

        EnsureCdRoot();

        if (!File.Exists(cdRoot + "1.avi")) return 1;

        Winmm.SendCommand("open cdaudio alias cdtrack");
        Winmm.SendCommand("set cdtrack time format tmsf");
        return 0;
    }

    /// <summary>
    /// 【作用】播放指定编号的 AVI 影片（PlayAvi @ 0x10001CF2）。
    /// 释放表面、关闭 DirectSound、尝试八种显示模式，再将 "%d.avi" 交给
    /// avivideo，绑定窗口、定位矩形、泵送消息直至结束；最后 stop/close、
    /// 恢复窗口过程、重建 DirectSound 与表面。
    /// noInterrupt 非 0 时写入 -1 哨兵，禁止按键跳过；0 时约 1 秒后允许跳过。
    /// 全部模式失败时返回重新初始化后的结果，不触碰 MCI。
    /// </summary>
    /// <param name="hwnd">游戏窗口句柄；0 表示使用 SDL 窗口。</param>
    /// <param name="id">AVI 编号（对应 "%d.avi"）。</param>
    /// <param name="noInterrupt">非 0=不可中断；0=可按键/点击跳过。</param>
    /// <returns>
    /// 【返回值】0 成功播放结束；-1 非 Windows 或无法启动；模式全失败时为 Screen.Create 结果。
    /// </returns>
    public static int PlayAvi(IntPtr hwnd, short id, short noInterrupt)
    {
        // Without MCI (avivideo) there is nothing to play.  The screen is left
        // untouched instead of being torn down for a movie that cannot start.
        if (!OperatingSystem.IsWindows()) return -1;

        Screen.ReleaseSurfaces();   // sub_1000120D
        Sound.Shutdown();           // ShutdownDSound

        var modeIndex = -1;
        for (var i = 0; i < AviModes.Length; i++)
        {
            var candidate = AviModes[i];
            if (Display.SetDisplayMode(candidate.Width, candidate.Height) == 0)
            {
                modeIndex = i;
                break;
            }
        }

        if (modeIndex < 0)
        {
            Sound.Init();
            return Screen.Create();  // sub_10001000
        }

        var mode = AviModes[modeIndex];

        // The exported signature takes the HWND from PAL.EXE.  A managed caller
        // has no window of its own, so zero means "use the SDL window".
        if (hwnd == IntPtr.Zero) hwnd = Display.WindowHandle;

        var path = id + ".avi";

        // lopen(PathName, 0): a plain existence probe next to the executable.
        if (!File.Exists(path))
        {
            EnsureCdRoot();
            path = cdRoot + id + ".avi";
        }

        var result = Winmm.SendCommand("open avivideo!" + path + " alias avi");
        if (result != 0) return result;

        result = Winmm.SendCommand("window avi handle " + hwnd.ToInt64());
        if (result != 0) return result;

        Winmm.SendCommand("put avi destination at " + mode.X + " " + mode.Y + " " + mode.W + " " + mode.H);

        Clock.AviStarted = noInterrupt != 0 ? -1 : 0;
        Winmm.SendCommand("play avi window from 0");
        Clock.AviPlaying = true;

        try
        {
            PumpAviMessages();
        }
        finally
        {
            Clock.AviPlaying = false;
            Winmm.SendCommand("stop avi wait");
            Winmm.SendCommand("close avi wait");
        }

        Sound.Init();                // InitDSound(hWnd)
        return Screen.Create();      // sub_10001000
    }

    /// <summary>
    /// The "while (dword_1000C068 &amp;&amp; GetMessageA(...)) TranslateMessage;
    /// DispatchMessageA" loop.  SDL has no window procedure to dispatch to, so
    /// the queue is pumped directly and the messages sub_10001C3C cares about
    /// are handled here.
    /// </summary>
    private static void PumpAviMessages()
    {
        var watchdog = 0;

        while (Clock.AviPlaying)
        {
            SDL.PumpEvents();

            while (SDL.PollEvent(out var e))
            {
                switch ((SDL.EventType)e.Type)
                {
                    case SDL.EventType.Quit:
                    case SDL.EventType.WindowCloseRequested:
                        // GetMessageA returns 0 on WM_QUIT, ending the loop.
                        Display.CloseRequested = true;
                        Clock.AviPlaying = false;
                        break;

                    case SDL.EventType.KeyDown:
                        SkipAvi();
                        break;

                    case SDL.EventType.MouseButtonDown:
                        // WM_LBUTTONDOWN (0x201) and WM_RBUTTONDOWN (0x204)
                        // only; SDL numbers the buttons 1 = left, 3 = right.
                        if (e.Button.Button == 1 || e.Button.Button == 3) SkipAvi();
                        break;
                }
            }

            if (!Clock.AviPlaying) break;

            SDL.Delay(10);

            // TimerProc does the MCI poll on its own thread.  If the host never
            // armed the multimedia timer (or killtimer left it dead) nothing
            // would ever clear dword_1000C068, so the same poll is run here
            // once per second -- [SAFETY] against a movie that never ends.
            watchdog += 10;
            if (!Clock.Active && watchdog >= 100)
            {
                watchdog = 0;
                Clock.PollAviStatus();
            }
        }
    }

    /// <summary>
    /// sub_10001C3C, the window procedure installed for the duration of the
    /// movie: WM_KEYDOWN, WM_LBUTTONDOWN and WM_RBUTTONDOWN stop playback, but
    /// only while dword_1000C068 is set and dword_1000C06C is exactly 1 (an
    /// interruptible movie is -1 and therefore not skippable).  WM_ERASEBKGND
    /// answered 1; SDL owns painting here, so there is no equivalent.
    /// </summary>
    private static void SkipAvi()
    {
        if (Clock.AviPlaying && Clock.AviStarted == 1) Clock.AviPlaying = false;
    }

    /// <summary>
    /// "if (!Destination) { strcpy(&amp;Destination, "A:\\"); while
    /// (GetDriveTypeA(&amp;Destination) != 5 &amp;&amp; Destination &lt;= 'Z')
    /// ++Destination; }" -- the letter is advanced one at a time and the loop
    /// ends on the first CD-ROM drive or once it runs past 'Z' (which leaves
    /// "[:" as the prefix, exactly like the original).
    /// </summary>
    private static void EnsureCdRoot()
    {
        if (cdRoot.Length != 0) return;

        for (var letter = 'A'; ; letter++)
        {
            cdRoot = letter + ":\\";
            if (Drive.GetDriveTypeOf(cdRoot) == Drive.CdRom || letter > 'Z') break;
        }
    }
}
