using System;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

public unsafe class MemoryApiTests
{
    [Fact]
    public void copymen_null_is_noop()
    {
        PalApi.copymen(IntPtr.Zero, IntPtr.Zero, 16);
        var buf = new byte[4];
        fixed (byte* p = buf)
            PalApi.copymen(IntPtr.Zero, (IntPtr)p, 4);
    }

    [Fact]
    public void copymen_copies_bytes_including_tail()
    {
        var src = new byte[] { 1, 2, 3, 4, 5, 6, 7, 0xAA };
        var dst = new byte[8];
        fixed (byte* s = src)
        fixed (byte* d = dst)
        {
            PalApi.copymen((IntPtr)d, (IntPtr)s, 7);
        }
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 0 }, dst);
    }

    [Fact]
    public void copymen_dword_aligned()
    {
        var src = new byte[] { 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88 };
        var dst = new byte[8];
        fixed (byte* s = src)
        fixed (byte* d = dst)
        {
            PalApi.copymen((IntPtr)d, (IntPtr)s, 8);
        }
        Assert.Equal(src, dst);
    }

    [Fact]
    public void clsmen_null_returns_zero()
    {
        Assert.Equal(0, PalApi.clsmen(IntPtr.Zero, 10));
    }

    [Fact]
    public void clsmen_odd_count_clears_extra_word()
    {
        var buf = new byte[12];
        for (int i = 0; i < buf.Length; i++) buf[i] = 0xFF;
        fixed (byte* p = buf)
        {
            Assert.Equal(0, PalApi.clsmen((IntPtr)p, 3));
        }
        for (int i = 0; i < 6; i++)
            Assert.Equal(0, buf[i]);
        Assert.Equal(0xFF, buf[6]);
    }
}
