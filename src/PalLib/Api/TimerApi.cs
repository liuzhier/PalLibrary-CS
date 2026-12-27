#nullable disable
using System;
using System.Threading;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的定时器与帧节奏入口。
/// 原版 10 ms 多媒体定时器由托管周期定时器替代（见 <see cref="Clock"/>）；
/// 两个等待函数在同一个帧计数器上自旋。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】启动 10 ms 定时器（settimer @ 0x100025DA）。
    /// 仅武装一次；重复调用由 <see cref="Clock.Start"/> 幂等处理。
    /// </summary>
    public static void settimer() => Clock.Start();

    /// <summary>
    /// 【作用】停止定时器（killtimer @ 0x1000260A）。
    /// 停止回调，但保留原版语义下的 uTimerID 状态。
    /// </summary>
    public static void killtimer() => Clock.Stop();

    /// <summary>
    /// 【作用】定时器回调入口（TimerProc @ 0x1000243B）。
    /// 对应 timeSetEvent 的回调签名；由托管定时器调用，推进帧计数。
    /// </summary>
    /// <param name="uTimerID">定时器 ID（原版 timeSetEvent 返回值）。</param>
    /// <param name="uMsg">消息码（未使用）。</param>
    /// <param name="dwUser">用户数据（未使用）。</param>
    /// <param name="dw1">保留。</param>
    /// <param name="dw2">保留。</param>
    public static void TimerProc(IntPtr uTimerID, uint uMsg, IntPtr dwUser, IntPtr dw1, IntPtr dw2) => Clock.Tick();

    /// <summary>
    /// 【作用】清零帧计数并等待至少 frames 个 tick（delay1 @ 0x100023E3）。
    /// 【原版缺陷】与 frames 的比较为无符号，负值会永不结束。
    /// </summary>
    /// <param name="frames">目标帧数（符号扩展为 32 位后再按无符号比较）。</param>
    public static void delay1(short frames)
    {
        var target = (int)frames;
        Clock.Frames = 0;

        // 原版忙等；Sleep(0) 仅改变 CPU 占用。
        while ((uint)target > (uint)Clock.Frames)
            Thread.Sleep(0);
    }

    /// <summary>
    /// 【作用】等待帧计数达到 frames 后清零（wtime @ 0x1000240F）。
    /// 等待前不重置计数（重置是 delay1 的职责）。
    /// 【原版缺陷】同 delay1：负值无符号比较导致挂起。
    /// </summary>
    /// <param name="frames">目标帧数。</param>
    public static void wtime(short frames)
    {
        var target = (int)frames;

        while ((uint)target > (uint)Clock.Frames)
            Thread.Sleep(0);

        Clock.Frames = 0;
    }

    /// <summary>
    /// 【作用】读取当前帧计数器（对应原版 dword_1000C058）。
    /// </summary>
    /// <value>【返回值】定时器已推进的帧数。</value>
    public static int FrameCounter => Clock.Frames;
}
