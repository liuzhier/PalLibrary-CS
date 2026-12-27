#nullable disable
using System;
using System.Threading;

namespace PalLib;

/// <summary>
/// 【作用】PALOLD.DLL 用 timeSetEvent(10, 5, ...) 安装的多媒体定时器及帧计数（dword_1000C058）。
/// 每个 tick：帧计数 +1（delay1/wtime 自旋）；调色板就绪后约每 10 tick 旋转三组色环；
/// AVI 播放时约每 100 tick 轮询 MCI 检测影片结束。
/// </summary>
internal static class Clock
{
    /// <summary>dword_1000C058 — TimerProc 递增，delay1/wtime 清零。</summary>
    private static int frames;

    /// <summary>【作用】当前帧计数（线程安全读写）。</summary>
    /// <value>【返回值】已推进的 tick 数。</value>
    public static int Frames
    {
        get => Volatile.Read(ref frames);
        set => Volatile.Write(ref frames, value);
    }

    /// <summary>dword_1000C0A8 — 调色板动画 tick 计数。</summary>
    private static int paletteTicks;

    /// <summary>dword_1000C0AC — AVI 状态轮询 tick 计数。</summary>
    private static int aviTicks;

    /// <summary>【作用】是否正在播放 AVI（dword_1000C068，见 PlayAvi）。</summary>
    public static bool AviPlaying;

    /// <summary>
    /// 【作用】AVI 可中断状态（dword_1000C06C）。PlayAvi 可中断存 -1、否则 0；
    /// TimerProc 首次轮询把 0 变为 1；仅当值为 1 时按键/点击可跳过。
    /// </summary>
    public static int AviStarted;

    /// <summary>【作用】多媒体定时器是否正在运行。</summary>
    /// <value>【返回值】true 表示 Timer 实例存活。</value>
    public static bool Active => timer != null;

    /// <summary>uTimerID != 0, i.e. settimer() has already been called once.</summary>
    private static bool timerArmed;

    private static Timer timer;

    /// <summary>
    /// 【作用】启动 10 ms 周期定时器（settimer @ 0x100025DA）。
    /// 对应 timeSetEvent(10, 5, TimerProc, 0, TIME_PERIODIC)，受 uTimerID==0 守卫。
    /// </summary>
    public static void Start()
    {
        if (timerArmed) return;

        timerArmed = true;
        timer = new Timer(OnTimer, null, 10, 10);
    }

    /// <summary>
    /// 【作用】停止定时器（killtimer @ 0x1000260A）。
    /// 【原版缺陷】timeKillEvent 不清除 uTimerID，之后 settimer 不再武装；本实现保留。
    /// </summary>
    public static void Stop()
    {
        if (!timerArmed) return;

        timer?.Dispose();
        timer = null;
    }

    private static void OnTimer(object state)
    {
        // The original callback is plain C running on a multimedia timer thread
        // and has no exception handling; a managed exception there would take
        // the process down, so it is swallowed instead.
        try
        {
            Tick();
        }
        catch (Exception)
        {
            // ignored
        }
    }

    /// <summary>【作用】定时器回调体（TimerProc @ 0x1000243B）：帧计数、色环、AVI 轮询。</summary>
    public static void Tick()
    {
        Interlocked.Increment(ref frames);

        // cmp dword_1000C05C, 0 -- the palette animation only runs after intpate.
        if (Screen.Palette.Initialized)
        {
            var previous = paletteTicks;
            paletteTicks++;

            // Note: "jl 10" tests the value *before* the increment, so the ring
            // turns on the 11th tick (~110 ms) and not on the 10th.
            if (previous >= 0x0A)
            {
                // cmp dword_1000C040, 0 -- the DirectDraw palette object.
                if (Screen.Initialized)
                {
                    paletteTicks = 0;

                    RotateEntries(240, 5);  // dword_10010690 + 0x3C0, 20 bytes
                    RotateEntries(246, 2);  // dword_10010690 + 0x3D8,  8 bytes
                    RotateEntries(249, 5);  // dword_10010690 + 0x3E4, 20 bytes

                    // IDirectDraw::WaitForVerticalBlank then
                    // IDirectDrawPalette::SetEntries(0, 240, 15, &entries[240]).
                    // The managed palette is read back by Display.Present, so
                    // there is nothing to upload here beyond the wait.
                    Screen.WaitForVerticalBlank();
                }
            }
        }

        // cmp dword_1000C068, 0
        if (AviPlaying)
        {
            var previous = aviTicks;
            aviTicks++;

            if (previous >= 0x64)
            {
                aviTicks = 0;
                PollAviStatus();
            }
        }
    }

    /// <summary>
    /// 【作用】约每秒一次的 MCI 状态轮询：started 0→1；非 playing 则结束影片。
    /// </summary>
    public static void PollAviStatus()
    {
        if (AviStarted == 0) AviStarted = 1;

        var status = Winmm.SendString("status avi mode", 0x0A);
        if (status != "playing") AviPlaying = false;
    }

    /// <summary>
    /// 【作用】将调色板环左移一项（TimerProc 中的 memcpy 三元组）。
    /// </summary>
    /// <param name="firstEntry">环起始索引。</param>
    /// <param name="dwords">环长度（以 dword/项计）。</param>
    private static void RotateEntries(int firstEntry, int dwords)
    {
        var entries = Screen.Palette.Entries;
        var offset = firstEntry * 4;
        var bytes = dwords * 4;

        Span<byte> head = stackalloc byte[4];
        entries.AsSpan(offset, 4).CopyTo(head);
        entries.AsSpan(offset + 4, bytes).CopyTo(entries.AsSpan(offset));
        head.CopyTo(entries.AsSpan(offset + bytes));
    }
}
