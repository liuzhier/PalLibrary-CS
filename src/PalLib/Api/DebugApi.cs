#nullable disable
using System;
using System.IO;

namespace PalLib;

/// <summary>
/// 仅供移植自动化检测使用的诊断 API；游戏本体从不调用。
/// PAL_CS_PORT 的冒烟运行器用其在无人工观察窗口的情况下记录画面内容。
/// </summary>
public static class DebugApi
{
    /// <summary>
    /// 【作用】模拟按住某个 DIK_* 扫描码若干毫秒，便于自动化走菜单。
    /// </summary>
    /// <param name="dik">DirectInput 扫描码（0..255）。</param>
    /// <param name="ms">持续毫秒数；≤0 则忽略。</param>
    public static void HoldKey(int dik, int ms)
    {
        if ((uint)dik >= (uint)Keyboard.KeyCount || ms <= 0) return;

        Keyboard.Forced[dik] = 0x80;
        var timer = new System.Threading.Thread(() =>
        {
            System.Threading.Thread.Sleep(ms);
            Keyboard.Forced[dik] = 0;
        });
        timer.IsBackground = true;
        timer.Start();
    }

    /// <summary>
    /// 【作用】生成后缓冲一行文字描述：使用了多少种调色板索引、前几项颜色。
    /// 全黑画面可能是空缓冲（0 索引）或死调色板，本函数可区分二者。
    /// </summary>
    /// <returns>
    /// 【返回值】描述字符串；屏幕未初始化时返回 "screen: not initialised"。
    /// </returns>
    public static string DescribeScreen()
    {
        if (!Screen.Initialized) return "screen: not initialised";

        var data = Screen.Back.Bytes;
        var pitch = Screen.Back.Pitch;
        var seen = new bool[256];
        var distinct = 0;
        for (var y = 0; y < Screen.Height; y++)
            for (var x = 0; x < Screen.Width; x++)
            {
                var index = data[y * pitch + x];
                if (seen[index]) continue;
                seen[index] = true;
                distinct++;
            }

        var palette = Screen.Palette;
        var text = "screen: " + distinct + " indices, palette0..7=";
        for (var i = 0; i < 8; i++)
            text += string.Format("{0:X2}{1:X2}{2:X2} ", palette.Red(i), palette.Green(i), palette.Blue(i));
        return text;
    }

    /// <summary>
    /// 【作用】将 320×200 后缓冲以原始调色板索引字节写出。
    /// </summary>
    /// <param name="path">输出文件路径。</param>
    /// <returns>
    /// 【返回值】成功 true；屏幕未初始化 false。
    /// </returns>
    public static bool SaveScreenRaw(string path)
    {
        if (!Screen.Initialized) return false;

        var data = Screen.Back.Bytes;
        var pitch = Screen.Back.Pitch;
        var raw = new byte[Screen.Width * Screen.Height];
        for (var y = 0; y < Screen.Height; y++)
            Array.Copy(data.ToArray(), y * pitch, raw, y * Screen.Width, Screen.Width);
        File.WriteAllBytes(path, raw);
        return true;
    }

    /// <summary>
    /// 【作用】将 320×200 后缓冲写为 24 位 BMP。
    /// </summary>
    /// <param name="path">输出 BMP 路径。</param>
    /// <returns>
    /// 【返回值】成功 true；屏幕未初始化 false。
    /// </returns>
    public static bool SaveScreenBmp(string path)
    {
        if (!Screen.Initialized) return false;

        const int width = Screen.Width;
        const int height = Screen.Height;
        const int rowBytes = width * 3;
        const int imageBytes = rowBytes * height;
        const int fileBytes = 14 + 40 + imageBytes;

        var data = Screen.Back.Bytes;
        var palette = Screen.Palette;

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        // BITMAPFILEHEADER
        writer.Write((byte)0x42);
        writer.Write((byte)0x4D);
        writer.Write(fileBytes);
        writer.Write(0);
        writer.Write(14 + 40);

        // BITMAPINFOHEADER, bottom-up rows, 24bpp BI_RGB
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(imageBytes);
        writer.Write(2835);
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);

        var row = new byte[rowBytes];
        for (var y = height - 1; y >= 0; y--)
        {
            var source = y * Screen.Back.Pitch;
            for (var x = 0; x < width; x++)
            {
                var index = data[source + x];
                row[x * 3 + 0] = palette.Blue(index);
                row[x * 3 + 1] = palette.Green(index);
                row[x * 3 + 2] = palette.Red(index);
            }
            writer.Write(row);
        }

        return true;
    }
}
