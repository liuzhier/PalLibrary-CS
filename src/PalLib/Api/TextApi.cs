#nullable disable
using System;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 的文本绘制入口 DrawString。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】在屏幕或指定缓冲绘制 ANSI 字符串（DrawString @ 0x1000262E）。
    /// VB4 以引用传递坐标，本重载完全镜像该签名（x/y 为指针）。
    /// </summary>
    /// <param name="text">ANSI（代码页）字节串指针，同原版交给 TextOutA 的缓冲。</param>
    /// <param name="x">X 坐标的 short 指针（VB ByRef）。</param>
    /// <param name="y">Y 坐标的 short 指针（VB ByRef）。</param>
    /// <param name="shadow">0=绘制黑色 (1,1) 阴影；非 0=不画阴影。</param>
    /// <param name="color">替换每个字形像素的调色板索引。</param>
    /// <param name="dest">目标：0=直接画到后缓冲并 Present；非 0=缓冲偏移，仅拷贝（sub_10004130）。</param>
    public static void DrawString(IntPtr text, IntPtr x, IntPtr y, short shadow, short color, IntPtr dest)
        => DrawString(text, *(short*)x, *(short*)y, shadow, color, dest);

    /// <summary>
    /// 【作用】在屏幕或指定缓冲绘制 ANSI 字符串（DrawString @ 0x1000262E）。
    /// 便捷重载：坐标以值传递。
    /// </summary>
    /// <param name="text">ANSI（代码页）字节串指针。</param>
    /// <param name="x">绘制起点 X。</param>
    /// <param name="y">绘制起点 Y。</param>
    /// <param name="shadow">0=画阴影；非 0=跳过阴影。</param>
    /// <param name="color">字形像素调色板索引。</param>
    /// <param name="dest">0=后缓冲并 Present；非 0=仅写入该偏移缓冲。</param>
    public static void DrawString(IntPtr text, short x, short y, short shadow, short color, IntPtr dest)
    {
        if (!Screen.Initialized) return;

        TextRenderer.Draw(text, shadow == 0, unchecked((byte)color));

        if (dest != IntPtr.Zero)
        {
            Screen.BlitLineTo(dest, x, y);
            return;
        }

        Screen.Back.BltKeyed(Screen.Line, x, y, Screen.LineColorKey);

        // 0x10002872: 行高 20，除非起点 y > 180。
        var height = y > 0xB4 ? Screen.Height - y : Screen.LineHeight;
        Screen.Present(x, y, Screen.Width - x, height);
    }
}
