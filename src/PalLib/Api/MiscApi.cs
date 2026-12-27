#nullable disable
using System;
using SDL3;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的杂项辅助：带原版舍入的内存清零/拷贝、Long 转换、应用生命周期钩子。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】模态消息框，对应原版 VB4 MsgBox 的致命路径报告。
    /// SDL 对话框在调用线程上模态，行为与原版 MessageBox 一致。
    /// </summary>
    /// <param name="text">消息正文。</param>
    /// <param name="title">标题。</param>
    /// <param name="cancelButton">true 时增加 Cancel 按钮。</param>
    /// <returns>
    /// 【返回值】VB 按钮 ID：1 = OK/Yes，2 = Cancel/No；失败时默认 1。
    /// </returns>
    public static int message_box(string text, string title, bool cancelButton)
    {
        var buttons = new SDL.MessageBoxButtonData[2];
        buttons[0] = new SDL.MessageBoxButtonData { ButtonID = 1, Text = "OK" };
        var count = 1;
        if (cancelButton)
        {
            buttons[1] = new SDL.MessageBoxButtonData { ButtonID = 2, Text = "Cancel" };
            count = 2;
        }

        var handle = System.Runtime.InteropServices.GCHandle.Alloc(buttons, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            var data = new SDL.MessageBoxData
            {
                Flags = SDL.MessageBoxFlags.Error,
                Window = IntPtr.Zero,
                Title = title ?? string.Empty,
                Message = text ?? string.Empty,
                NumButtons = count,
                Buttons = handle.AddrOfPinnedObject(),
            };

            if (SDL.ShowMessageBox(in data, out var button))
                return button;
        }
        finally
        {
            handle.Free();
        }

        return 1;
    }

    /// <summary>
    /// 【作用】读取 MKF 块解压后大小的一半（WORD 数）（paksize @ 0x100014FB）。
    /// 块首 dword 为解压字节数；游戏用其一半作为 WORD 计数（64000 → 32000）。
    /// 右移为算术移位（sar），与 listing 一致。
    /// </summary>
    /// <param name="source">压缩块指针（首 4 字节为解压长度）。</param>
    /// <returns>
    /// 【返回值】*(int*)source &gt;&gt; 1；source 为空时返回 0。
    /// </returns>
    public static int paksize(IntPtr source)
    {
        if (source == IntPtr.Zero)
            return 0;

        return *(int*)source >> 1;
    }

    /// <summary>
    /// 【作用】恒等函数（arrayptr @ 0x10002D21）。
    /// VB4 以 Long 地址传递数组，本导出仅按调用约定把同一地址交回。
    /// </summary>
    /// <param name="a1">任意 32 位值（通常为数组地址）。</param>
    /// <returns>
    /// 【返回值】原样返回 a1。
    /// </returns>
    public static int arrayptr(int a1) => a1;

    /// <summary>
    /// 【作用】按原版舍入规则清零缓冲（clsmen @ 0x10002D07）。
    /// 清 4*(count&gt;&gt;1) 字节；若 count 为奇再清一个 WORD。实际覆盖 count 个 WORD。
    /// 游戏传入的字节计数恒为偶数，故行为与“清 count 个 WORD”等价。
    /// </summary>
    /// <param name="dest">目标缓冲。</param>
    /// <param name="count">以 WORD 为单位的长度语义（见上）。</param>
    /// <returns>
    /// 【返回值】恒为 0；dest 为空时亦为 0。
    /// </returns>
    public static int clsmen(IntPtr dest, uint count)
    {
        if (dest == IntPtr.Zero)
            return 0;

        var bytes = 4 * (int)(count >> 1);
        new Span<byte>((void*)dest, bytes).Clear();

        var tail = (byte*)dest + bytes;
        for (var i = (int)(count & 1); i != 0; i--)
        {
            *(ushort*)tail = 0;
            tail += 2;
        }

        return 0;
    }

    /// <summary>
    /// 【作用】按原版顺序拷贝内存（copymen @ 0x10002D05）。
    /// 先拷尾部 count&amp;3 字节，再以 dword 拷主体 count&gt;&gt;2，与两条 rep mov 顺序一致。
    /// </summary>
    /// <param name="dest">目标地址。</param>
    /// <param name="source">源地址。</param>
    /// <param name="count">字节数。</param>
    public static void copymen(IntPtr dest, IntPtr source, uint count)
    {
        if (dest == IntPtr.Zero || source == IntPtr.Zero)
            return;

        var tail = (int)(count & 3);
        var body = 4 * (int)(count >> 2);

        Buffer.MemoryCopy((void*)source, (void*)dest, tail, tail);
        Buffer.MemoryCopy((void*)((byte*)source + tail), (void*)((byte*)dest + tail), body, body);
    }

    /// <summary>
    /// 【作用】将 16 位值写入 32 位 Long（cvlong @ 0x10004179）。
    /// listing 写完整 dword；导出只 pop 指针，值在 EAX，调用方须传真实 DWORD 目标（VB Long）。
    /// </summary>
    /// <param name="value">要写入的 16 位值（零扩展到 32 位）。</param>
    /// <param name="dest">目标 DWORD 指针。</param>
    /// <returns>
    /// 【返回值】写入的 value（低 16 位语义）；dest 为空时仍返回 value。
    /// </returns>
    public static int cvlong(ushort value, IntPtr dest)
    {
        if (dest == IntPtr.Zero)
            return value;

        *(uint*)dest = value;
        return value;
    }

    /// <summary>
    /// 【作用】应用暂停/恢复钩子（StopApp @ 0x10002A5B）。
    /// a1 != 0：timeKillEvent，停止 10 ms 定时器。
    /// a1 == 0：恢复显示模式、整帧 blit（sub_10002944(NULL)）、重新 timeSetEvent(10,5,TimerProc,0,1)。
    /// 返回的 timer id 游戏不观察，本实现返回 0。
    /// </summary>
    /// <param name="a1">非 0=停止定时器；0=Present + 重启定时器。</param>
    /// <returns>
    /// 【返回值】恒为 0。
    /// </returns>
    public static uint StopApp(short a1)
    {
        if (a1 != 0)
        {
            Clock.Stop();
            return 0;
        }

        Screen.Present();
        Clock.Start();
        return 0;
    }

    /// <summary>
    /// 【作用】DLL 入口点桩（DllEntryPoint）。
    /// 原版 DLL 入口；托管库无真实 DllMain，恒返回成功。
    /// </summary>
    /// <param name="hinstDll">模块句柄。</param>
    /// <param name="fdwReason">DLL_PROCESS_ATTACH 等原因码。</param>
    /// <param name="lpvReserved">保留。</param>
    /// <returns>
    /// 【返回值】恒为 1（成功）。
    /// </returns>
    public static int DllEntryPoint(IntPtr hinstDll, uint fdwReason, IntPtr lpvReserved) => 1;
}
