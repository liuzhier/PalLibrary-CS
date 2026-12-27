#nullable disable
using System;
using System.Buffers;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 中 VB 代码用于读取 MKF 压缩块的入口：unpak / paksize。
/// 压缩块首 dword 为解压后字节数；paksize 将其右移 1 得到 WORD 个数；unpak 从第 4 字节起解码。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】解压 MKF 压缩块（unpak @ 0x10002B1C）。
    /// 自适应 Huffman + LZ77 解码器；每次调用重置模型为 DLL 模板，各块互相独立。
    /// 调用方拥有两个缓冲区；output 须足够容纳解压结果；packed 末尾应多可读 3 字节
    /// （原版在比特位上 peek dword）。
    /// </summary>
    /// <param name="packed">压缩数据指针（首 4 字节为解压后长度）。</param>
    /// <param name="output">解压输出缓冲区指针，调用方保证容量足够。</param>
    /// <returns>
    /// 【返回值】实际写入的字节数（原版 dword_1000D560）；指针无效时返回 0。
    /// </returns>
    public static int unpak(IntPtr packed, IntPtr output)
    {
        if (packed == IntPtr.Zero || output == IntPtr.Zero)
            return 0;

        return PakTree.Unpak((byte*)packed, (byte*)output);
    }

    /// <summary>
    /// 【作用】托管安全重载：供 PAL_CS_PORT 等托管调用方使用。
    /// 将压缩块复制到带填充的临时缓冲，防止超前读取越界；用声明长度限制写入。
    /// </summary>
    /// <param name="packed">压缩数据只读跨度（至少 4 字节）。</param>
    /// <param name="output">解压输出跨度。</param>
    /// <returns>
    /// 【返回值】实际写入字节数；输入过短或输出为空时返回 0。
    /// </returns>
    public static int unpak(ReadOnlySpan<byte> packed, Span<byte> output)
    {
        if (packed.Length < 4 || output.Length == 0)
            return 0;

        var size = Math.Min(output.Length, (int)Math.Min(int.MaxValue, BitConverter.ToUInt32(packed)));

        var scratch = ArrayPool<byte>.Shared.Rent(packed.Length + 8);
        try
        {
            scratch.AsSpan().Clear();
            packed.CopyTo(scratch);

            fixed (byte* p = scratch)
            fixed (byte* o = output)
                return PakTree.Unpak(p, o, (uint)size);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(scratch);
        }
    }
}
