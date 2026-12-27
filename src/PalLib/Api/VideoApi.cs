#nullable disable
using System;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的图形入口。
/// 渲染层本身不复刻：DirectDraw 对象、SetDisplayMode、表面创建与 Blt 到屏幕路径
/// 由 SDL3 替代（见 <see cref="Display"/>）。凡操作 8bpp 像素缓冲的逻辑均按 listing 逐句翻译。
/// </summary>
public static unsafe partial class PalApi
{
    // ---------------------------------------------------------------- mode ----

    /// <summary>
    /// 【作用】初始化 320×200×8 显示模式（SetMode @ 0x1000130F）。
    /// 原版：若 lpDD 已存在返回 -1；否则 DirectDrawCreate、SetCooperativeLevel(hwnd, 0x11)、
    /// SetDisplayMode(320x200x8) 及 sub_10001000 构建表面集。
    /// </summary>
    /// <param name="hwnd">游戏主窗口句柄（原版 SetCooperativeLevel 用；SDL 后端由 Screen 内部管理）。</param>
    /// <returns>
    /// 【返回值】0 成功；-1 已初始化或创建失败。
    /// </returns>
    public static int SetMode(IntPtr hwnd)
    {
        if (Screen.Initialized)
            return -1;

        return Screen.Create() == 0 ? 0 : -1;
    }

    /// <summary>
    /// 【作用】释放显示模式与表面（ResetMode @ 0x10001394）。
    /// 原版：sub_1000120D 释放表面，再 IDirectDraw::Release，lpDD = 0。
    /// </summary>
    public static void ResetMode()
    {
        if (!Screen.Initialized)
            return;

        Screen.Release();
    }

    /// <summary>
    /// 【作用】清屏占位（ClrScr @ 0x100013CB）。
    /// 原版二进制中为空函数（仅 prologue/epilogue），保留为空操作。
    /// </summary>
    public static void ClrScr()
    {
    }

    /// <summary>
    /// 【作用】查询用户是否关闭了 SDL 窗口（对应 VB DoEvents 可观测的退出意图）。
    /// </summary>
    /// <value>【返回值】true 表示用户请求关闭窗口。</value>
    public static bool QuitRequested => Display.CloseRequested;

    /// <summary>
    /// 【作用】泵送挂起窗口事件、不绘制（供宿主游戏循环调用）。
    /// </summary>
    public static void DoEvents() => Display.PumpEvents();

    // ------------------------------------------------------------- palette ----

    /// <summary>
    /// 【作用】将 768 字节 6 位 RGB 装入 256 项调色板（intpate @ 0x100013D6）。
    /// 每通道左移 2 位变为 8 位；原版在 SetEntries 后返回 HRESULT。
    /// SDL3 无 SetEntries，本实现返回 0 并 Present。
    /// </summary>
    /// <param name="rgb">768 字节指针，格式为 256×(R,G,B) 各 6 位有效。</param>
    /// <returns>
    /// 【返回值】0（成功）；屏幕未初始化时亦为 0。
    /// </returns>
    public static int intpate(IntPtr rgb)
    {
        if (!Screen.Initialized)
            return 0;

        var src = (byte*)rgb;
        var entries = Screen.Palette.Entries;
        var allBlack = true;

        Screen.Palette.Initialized = false;

        for (var i = 0; i < Palette.Count; i++)
        {
            var r = (byte)(src[i * 3 + 0] * 4);
            var g = (byte)(src[i * 3 + 1] * 4);
            var b = (byte)(src[i * 3 + 2] * 4);

            entries[i * 4 + 0] = r;
            entries[i * 4 + 1] = g;
            entries[i * 4 + 2] = b;
            entries[i * 4 + 3] = 0;

            // The test is on the whole dword, so a green- or blue-only entry
            // also clears the flag (peFlags is always 0 here).
            if (r != 0 || g != 0 || b != 0) allBlack = false;
        }

        // The original then waits for vertical blank and calls SetEntries(0,0,256),
        // which makes the new palette visible immediately.
        Screen.Palette.AllBlack = allBlack;
        Screen.Palette.Initialized = true;

        Screen.Present();
        return 0;
    }

    /// <summary>
    /// 【作用】将表中某一项的 3 字节颜色复制到全部 256 项（corpate @ 0x10003126）。
    /// 颜色在循环前只读一次，故 src 与 dest 可为同一表。
    /// </summary>
    /// <param name="index">颜色项下标（无符号，×3 得字节偏移）。</param>
    /// <param name="table">768 字节调色板表指针（每项 3 字节，非 PALETTEENTRY）。</param>
    /// <returns>
    /// 【返回值】读到的前 16 位字（低 16 位颜色分量）。
    /// </returns>
    public static short corpate(ushort index, IntPtr table)
    {
        var source = (byte*)table + (ushort)(index * 3);
        var entry = *(ushort*)source;
        var third = source[2];

        var dest = (byte*)table;
        for (var i = 0; i < Palette.Count; i++)
        {
            *(ushort*)dest = entry;
            dest[2] = third;
            dest += 3;
        }

        return (short)entry;
    }

    /// <summary>
    /// 【作用】将 source 中 index 处 48 字节块重复 16 次写入 dest（fupate @ 0x100030F1）。
    /// 16×48=768 字节；listing 每次 rep movsd 前重载源指针，故 dest 得到同一 48 字节的重复。
    /// 乘法为 16 位 imul。
    /// </summary>
    /// <param name="index">块下标（×0x30 得源偏移）。</param>
    /// <param name="dest">768 字节目标缓冲。</param>
    /// <param name="source">源调色板/淡入表基址。</param>
    /// <returns>
    /// 【返回值】计算出的字节偏移（unsigned short）(index * 0x30)。
    /// </returns>
    public static int fupate(short index, IntPtr dest, IntPtr source)
    {
        var offset = (ushort)((short)index * 0x30);
        var block = (byte*)source + offset;
        var target = (byte*)dest;

        for (var i = 0; i < 0x10; i++)
        {
            Buffer.MemoryCopy(block, target, 0x30, 0x30);
            target += 0x30;
        }

        return offset;
    }

    /// <summary>
    /// 【作用】fupate 的 VB4 Long 地址重载（第三参为 int）。
    /// </summary>
    /// <param name="index">块下标。</param>
    /// <param name="dest">目标缓冲。</param>
    /// <param name="source">源地址（32 位 Long）。</param>
    public static void fupate(short index, IntPtr dest, int source) => fupate(index, dest, (IntPtr)source);

    /// <summary>
    /// 【作用】将 dest 各字节向 src 对应值逼近一步（调色板淡入/淡出，cvpate @ 0x100030C6）。
    /// 比较按有符号字节：≥0x80 视为负；淡入表可含 300..355 等 6 位表达不到的值。
    /// </summary>
    /// <param name="dest">当前 768 字节表（就地修改）。</param>
    /// <param name="src">目标 768 字节表。</param>
    /// <returns>
    /// 【返回值】最后写入的有符号字节。
    /// </returns>
    public static sbyte cvpate(IntPtr dest, IntPtr src)
    {
        var dst = (byte*)dest;
        var s = (byte*)src;

        sbyte result = 0;
        for (var i = 0; i < 768; i++)
        {
            var current = (sbyte)dst[i];
            var target = (sbyte)s[i];

            if (current != target)
            {
                if (current <= target)
                    current += 2;
                current--;
            }

            result = current;
            dst[i] = (byte)current;
        }

        return result;
    }

    /// <summary>
    /// 【作用】按系数缩放 6 位通道（expate @ 0x1000309E）。
    /// dest[i] = (byte)((ushort)(src[i] * factor) &gt;&gt; 6)，共 count 字节。
    /// count 为 16 位实参但循环计数器为 32 位，原版 count==0 会跑 4 GiB；本移植视为无操作。
    /// </summary>
    /// <param name="dest">输出缓冲。</param>
    /// <param name="src">输入缓冲。</param>
    /// <param name="count">处理字节数；0 时安全返回 0。</param>
    /// <param name="factor">缩放因子。</param>
    /// <returns>
    /// 【返回值】最后一次缩放结果（低字节意义）。
    /// </returns>
    public static short expate(IntPtr dest, IntPtr src, ushort count, short factor)
    {
        // [SAFETY] The original's counter is a 32-bit int initialised from the
        // 16-bit argument and decremented in a do/while, so count == 0 makes it
        // walk 2^32 steps (0 -> -1 -> ... -> -2^31 -> ... -> 0) and overwrite
        // 4 GiB.  The port treats it as no work.
        if (count == 0)
            return 0;

        var d = (byte*)dest;
        var s = (byte*)src;
        var scale = (ushort)factor;

        short result = 0;
        for (var i = 0; i < count; i++)
        {
            // (unsigned short)(factor * byte) then >> 6, low byte stored.
            var value = unchecked((ushort)(s[i] * scale));
            result = (short)(value >> 6);
            d[i] = (byte)result;
        }

        return result;
    }

    /// <summary>
    /// 【作用】expate 的 int 参数便捷重载。
    /// </summary>
    /// <param name="dest">输出缓冲。</param>
    /// <param name="src">输入缓冲。</param>
    /// <param name="count">字节数（截断为 ushort）。</param>
    /// <param name="factor">缩放因子（截断为 short）。</param>
    /// <returns>【返回值】同 <see cref="expate(IntPtr, IntPtr, ushort, short)"/>。</returns>
    public static short expate(IntPtr dest, IntPtr src, int count, int factor)
        => expate(dest, src, unchecked((ushort)count), unchecked((short)factor));

    // ------------------------------------------------------- screen buffers ----

    /// <summary>
    /// 【作用】将后缓冲整帧拷贝到 dest（pushscr @ 0x10002F9B 一带）。
    /// </summary>
    /// <param name="dest">目标缓冲，容量至少 Screen.Back.ByteCount。</param>
    public static void pushscr(IntPtr dest)
    {
        if (!Screen.Initialized) return;

        var src = (byte*)Screen.Lock();
        Buffer.MemoryCopy(src, (void*)dest, Screen.Back.ByteCount, Screen.Back.ByteCount);
        Screen.Unlock();
    }

    /// <summary>
    /// 【作用】将 src 整帧写回后缓冲并 Present（popscr）。
    /// </summary>
    /// <param name="src">源帧缓冲。</param>
    public static void popscr(IntPtr src)
    {
        if (!Screen.Initialized) return;

        var dest = (byte*)Screen.Lock();
        Buffer.MemoryCopy((void*)src, dest, Screen.Back.ByteCount, Screen.Back.ByteCount);
        Screen.Unlock();
        Screen.Present();
    }

    /// <summary>
    /// 【作用】就地淡入/淡出一帧的低半字节（popscrb @ 0x10002FE3）。
    /// 不碰屏幕：遍历给定缓冲的 16000 个 dword，对每个低 nibble 加上 delta
    ///（按字节，≥0x80 变负则两 nibble 清零），&gt;15 钳制为 15。
    /// </summary>
    /// <param name="src">就地修改的帧缓冲（16000 dword = 64000 字节）。</param>
    /// <param name="delta">加到每个低 nibble 的有符号偏移。</param>
    /// <returns>
    /// 【返回值】最后一个重建的 dword（作为 int）。
    /// </returns>
    public static int popscrb(IntPtr src, int delta)
    {
        var buffer = (uint*)src;
        var low = (byte)(sbyte)(byte)delta;

        var result = 0u;
        for (var i = 0; i < 16000; i++)
        {
            var value = buffer[i];
            var high = value & 0xF0F0F0F0u;
            var lowNibbles = value & 0x0F0F0F0Fu;

            var packed = 0u;
            for (var byteIndex = 0; byteIndex < 4; byteIndex++)
            {
                var shift = byteIndex * 8;

                // Byte arithmetic: the listing adds into LOBYTE(v8) and then
                // tests bit 7, so a negative sum clears both nibbles of the
                // pixel instead of clamping at zero.
                var current = (byte)(((lowNibbles >> shift) & 0x0F) + low);

                if ((current & 0x80) != 0)
                {
                    current = 0;
                    high &= ~(0xF0u << shift);
                }
                else if (current > 0x0F)
                {
                    current = 0x0F;
                }

                packed |= (uint)current << shift;
            }

            result = packed | high;
            buffer[i] = result;
        }

        return (int)result;
    }

    /// <summary>
    /// 【作用】每隔 6 字节恢复一像素（溶解/擦除步进，popscr6 @ 0x10003FC9）。
    /// </summary>
    /// <param name="src">源帧基址。</param>
    /// <param name="offset">起始字节偏移（0..5 选择相位）。</param>
    public static void popscr6(IntPtr src, int offset)
    {
        if (!Screen.Initialized) return;

        var source = (byte*)src + offset;
        var dest = (byte*)Screen.Lock() + offset;
        var limit = (byte*)Screen.Back.Data + 0xFA00;

        while (dest < limit)
        {
            *dest = *source;
            source += 6;
            dest += 6;
        }

        Screen.Unlock();
        Screen.Present();
    }

    /// <summary>
    /// 【作用】同 popscr6，但限制步进次数（popscr6a @ 0x10004009）。
    /// </summary>
    /// <param name="src">源帧基址。</param>
    /// <param name="offset">起始字节偏移。</param>
    /// <param name="count">最多写入的像素数。</param>
    public static void popscr6a(IntPtr src, int offset, int count)
    {
        if (!Screen.Initialized) return;

        var source = (byte*)src + offset;
        var dest = (byte*)Screen.Lock() + offset;
        var limit = (byte*)Screen.Back.Data + 0xFA00;

        while (count-- > 0 && dest < limit)
        {
            *dest = *source;
            source += 6;
            dest += 6;
        }

        Screen.Unlock();
        Screen.Present();
    }

    /// <summary>
    /// 【作用】填充包含端点的矩形：保留像素低 nibble，高 nibble 替换为 color（rblk @ 0x10003EC7）。
    /// </summary>
    /// <param name="x1">左（含）。</param>
    /// <param name="y1">上（含）。</param>
    /// <param name="x2">右（含）。</param>
    /// <param name="y2">下（含）。</param>
    /// <param name="color">写入高 nibble 的颜色字节（低 4 位通常为 0）。</param>
    public static void rblk(short x1, short y1, short x2, short y2, short color)
    {
        if (!Screen.Initialized) return;

        var left = Math.Max((int)x1, 0);
        var top = Math.Max((int)y1, 0);
        var right = Math.Min((int)x2, Screen.Width - 1);
        var bottom = Math.Min((int)y2, Screen.Height - 1);
        if (right < left || bottom < top) return;

        var rowBytes = (ushort)(right - left + 1);
        var rows = (ushort)(bottom - top + 1);
        var value = (byte)color;

        var dest = (byte*)Screen.Lock() + top * Screen.Back.Pitch + left;

        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < rowBytes; x++)
                dest[x] = (byte)((dest[x] & 0x0F) | value);

            dest += Screen.Back.Pitch;
        }

        Screen.Unlock();
        Screen.Present(left, top, rowBytes, rows);
    }
}
