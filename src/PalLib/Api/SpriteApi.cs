#nullable disable
using System;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的精灵（Sprite）绘制入口。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】将 RLE 精灵绘制到目标缓冲（putp @ 0x10002E29）。
    /// sprite 指向宽高对开头的 RLE 位图；dest 为 0 时锁定后缓冲并 Present 绘制区域；
    /// shade 仅 mode 1/2 使用；mode 选择四种行例程之一，并决定是否应用 vwindow 裁剪
    /// （mode 0 用视口，其它重置为全屏）。
    /// </summary>
    /// <param name="spriteX">精灵绘制目标 X（屏幕/缓冲坐标）。</param>
    /// <param name="spriteY">精灵绘制目标 Y。</param>
    /// <param name="sprite">RLE 精灵数据指针（首为宽高）。</param>
    /// <param name="dest">目标基址；0 表示后缓冲并 Present。</param>
    /// <param name="shade">明暗/着色参数，仅 mode 1 与 2 读取。</param>
    /// <param name="mode">绘制模式：0=使用 vwindow；其它=全屏裁剪 + 对应行例程。</param>
    /// <returns>
    /// 【返回值】由 <see cref="SpriteBlitter.Put"/> 决定（原版多为绘制状态/错误码）。
    /// </returns>
    public static int putp(short spriteX, short spriteY, IntPtr sprite, IntPtr dest, int shade, int mode)
        => SpriteBlitter.Put(spriteX, spriteY, sprite, dest, shade, mode);

    /// <summary>
    /// 【作用】设置精灵绘制裁剪视口（vwindow @ 0x10002D28）。
    /// 右、下坐标为包含端点（inclusive）。
    /// </summary>
    /// <param name="left">视口左边界（含）。</param>
    /// <param name="top">视口上边界（含）。</param>
    /// <param name="right">视口右边界（含）。</param>
    /// <param name="bottom">视口下边界（含）。</param>
    public static void vwindow(int left, int top, int right, int bottom)
        => SpriteBlitter.SetWindow(left, top, right, bottom);
}
