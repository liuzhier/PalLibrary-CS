using System;
using System.IO;
using System.Runtime.InteropServices;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

/// <summary>
/// unpak 对照：使用从零售 FIRE.MKF 抽出的真实压缩块（chunk 19）。
/// </summary>
public unsafe class UnpakTests
{
    private static byte[] LoadFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "fire_chunk19.bin");
        Assert.True(File.Exists(path), "missing fixture: " + path);
        return File.ReadAllBytes(path);
    }

    [Fact]
    public void unpak_span_writes_declared_size()
    {
        var packed = LoadFixture();
        var declared = BitConverter.ToInt32(packed, 0);
        Assert.True(declared > 0 && declared < 1_000_000);

        var output = new byte[declared + 16];
        var written = PalApi.unpak(packed, output);
        Assert.Equal(declared, written);
    }

    [Fact]
    public void unpak_is_deterministic()
    {
        var packed = LoadFixture();
        var declared = BitConverter.ToInt32(packed, 0);
        var a = new byte[declared];
        var b = new byte[declared];
        Assert.Equal(declared, PalApi.unpak(packed, a));
        Assert.Equal(declared, PalApi.unpak(packed, b));
        Assert.Equal(a, b);
    }

    [Fact]
    public void unpak_pointer_overload_matches_span()
    {
        var packed = LoadFixture();
        var declared = BitConverter.ToInt32(packed, 0);
        var viaSpan = new byte[declared];
        Assert.Equal(declared, PalApi.unpak(packed, viaSpan));

        var viaPtr = new byte[declared];
        fixed (byte* p = packed)
        fixed (byte* o = viaPtr)
        {
            var n = PalApi.unpak((IntPtr)p, (IntPtr)o);
            Assert.Equal(declared, n);
        }
        Assert.Equal(viaSpan, viaPtr);
    }

    [Fact]
    public void paksize_matches_declared_half()
    {
        var packed = LoadFixture();
        fixed (byte* p = packed)
        {
            var half = PalApi.paksize((IntPtr)p);
            var declared = BitConverter.ToInt32(packed, 0);
            Assert.Equal(declared >> 1, half);
        }
    }
}
