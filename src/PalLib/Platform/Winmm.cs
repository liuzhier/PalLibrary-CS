#nullable disable
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PalLib;

/// <summary>
/// 【作用】winmm 薄封装：PALOLD.DLL 的 MCI 调用（mciSendStringA 播放 AVI 与 "status avi mode" 轮询）。
/// MCI 为系统服务，不属于 SDL3 替换的渲染层。
/// </summary>
internal static class Winmm
{
    [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder returnString, int returnLength, IntPtr hwndCallback);

    /// <summary>
    /// 【作用】发送 MCI 命令并取回字符串结果（mciSendStringA(command, buffer, returnLength, 0)）。
    /// 出错时返回空字符串。ANSI/宽字符入口仅返回缓冲字符宽度不同。
    /// </summary>
    /// <param name="command">MCI 命令字符串。</param>
    /// <param name="returnLength">返回缓冲字符容量。</param>
    /// <returns>
    /// 【返回值】成功时为 MCI 返回文本；失败为空串。
    /// </returns>
    public static string SendString(string command, int returnLength)
    {
        var buffer = new StringBuilder(returnLength > 0 ? returnLength : 1);
        var result = mciSendString(command, buffer, returnLength, IntPtr.Zero);
        return result == 0 ? buffer.ToString() : string.Empty;
    }

    /// <summary>
    /// 【作用】发送无返回缓冲的 MCI 命令（PlayAvi 所用形式：mciSendStringA(command, 0, 0, 0)）。
    /// </summary>
    /// <param name="command">MCI 命令字符串。</param>
    /// <returns>
    /// 【返回值】MCI 错误码（0 = 成功），供分支判断。
    /// </returns>
    public static int SendCommand(string command) => mciSendString(command, null, 0, IntPtr.Zero);
}
