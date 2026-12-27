#nullable disable
using System;
using System.IO;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的输入入口。
/// DirectInput 已移除，由 SDL3 提供同等键盘状态（见 <see cref="Keyboard"/>）。
/// 导出函数保持原签名与状态机，包括调用方拥有的逐键字节数组。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】初始化输入设备（InitInput @ 0x10002114）。
    /// 原版：复制 GUID_SysKeyboard；若 dword_1000C04C 已置则返回 -1；
    /// DirectInputCreateA → CreateDevice → SetDataFormat → SetCooperativeLevel(0x0A) → Acquire，
    /// 并 memset(byte_10010590, 0, 0x100)。
    /// SDL3 无需设备枚举，仅建模“已初始化”状态与两个句柄语义。
    /// </summary>
    /// <param name="hInst">模块实例句柄（原版 DirectInputCreateA 参数；本实现忽略）。</param>
    /// <param name="hwnd">窗口句柄（原版 SetCooperativeLevel 参数；本实现忽略）。</param>
    /// <returns>
    /// 【返回值】0 成功；-1 表示已初始化（与原版“已存在则失败”一致）。
    /// </returns>
    public static int InitInput(IntPtr hInst, IntPtr hwnd)
    {
        if (Keyboard.InputCreated)
            return -1;

        Keyboard.InputCreated = true;
        Keyboard.DeviceCreated = true;

        Array.Clear(Keyboard.Raw, 0, Keyboard.KeyCount);
        return 0;
    }

    /// <summary>
    /// 【作用】关闭输入设备（ShutDownInput @ 0x10002248）。
    /// Unacquire + Release 键盘设备，再 Release DirectInput 对象，两句柄置 0。
    /// </summary>
    public static void ShutDownInput()
    {
        if (Keyboard.DeviceCreated)
        {
            // Unacquire + Release on the device.
            Keyboard.DeviceCreated = false;
        }

        if (Keyboard.InputCreated)
        {
            // Release on the DirectInput object.
            Keyboard.InputCreated = false;
        }
    }

    /// <summary>
    /// 【作用】轮询键盘并更新调用方的 256 字节状态机数组（ReadKey @ 0x100022B1）。
    /// GetDeviceState(0x100, …) 后对每个扫描码：
    ///   按下且 previous &lt; 2 → 2（刚按下）
    ///   按下且 previous ≥ 2 → 3（持续按下）
    ///   松开且 previous &lt; 2 → 0（持续松开）
    ///   松开且 previous ≥ 2 → 1（刚松开）
    /// 调用方数组既是输入也是输出。
    /// </summary>
    /// <param name="keyArray">256 字节键状态数组指针（调用方拥有，读写）。</param>
    public static void ReadKey(IntPtr keyArray)
    {
        // GetDeviceState fails when no device exists and leaves byte_10010590
        // untouched; mirror that by simply not polling.
        if (Keyboard.InputCreated)
            Keyboard.Poll();

        var keys = (byte*)keyArray;

        for (var i = 0; i < Keyboard.KeyCount; i++)
        {
            var previous = keys[i];

            if (Keyboard.Raw[i] != 0)
                keys[i] = previous < 2 ? (byte)2 : (byte)3;
            else
                keys[i] = previous < 2 ? (byte)0 : (byte)1;
        }
    }

    /// <summary>
    /// 【作用】读取一次键状态并返回第一个“刚按下”的游戏键码（CKey @ 0x1000236E）。
    /// 内部先调用 ReadKey，再遍历 27 组 (扫描码, 游戏键) 映射，返回第一个状态为 2 的游戏键。
    /// </summary>
    /// <param name="keyArray">256 字节键状态数组（同 ReadKey）。</param>
    /// <returns>
    /// 【返回值】匹配到的游戏键码；无匹配返回 0。
    /// </returns>
    public static short CKey(IntPtr keyArray)
    {
        ReadKey(keyArray);

        var keys = (byte*)keyArray;
        var result = (short)0;

        for (var i = 0; i < Keyboard.MapCount; i++)
        {
            if (keys[Keyboard.KeyMap[i * 2]] == 2)
                result = Keyboard.KeyMap[i * 2 + 1];

            if (result != 0) break;
        }

        return result;
    }

    /// <summary>
    /// 【作用】从 PAL.INI 读取 4 字节键定义（GetKeyDefine @ 0x10002AB7）。
    /// 原版 _lopen("PAL.INI", OF_READ) 读 4 字节；打开失败则填充 'H','P','K','M'。
    /// </summary>
    /// <param name="lpBuffer">至少 4 字节的输出缓冲指针。</param>
    public static void GetKeyDefine(IntPtr lpBuffer)
    {
        var buffer = (byte*)lpBuffer;

        FileStream file;
        try
        {
            file = new FileStream("PAL.INI", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (IOException)
        {
            file = null;
        }
        catch (UnauthorizedAccessException)
        {
            file = null;
        }

        if (file == null)
        {
            buffer[0] = (byte)'H';
            buffer[1] = (byte)'P';
            buffer[2] = (byte)'K';
            buffer[3] = (byte)'M';
            return;
        }

        using (file)
        {
            var read = 0;
            while (read < 4)
            {
                var count = file.Read(new Span<byte>(buffer + read, 4 - read));
                if (count <= 0) break;
                read += count;
            }
        }
    }
}
