using System;
using System.Runtime.InteropServices;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

public unsafe class MiscApiTests
{
    [Fact]
    public void paksize_null_returns_zero()
    {
        Assert.Equal(0, PalApi.paksize(IntPtr.Zero));
    }

    [Fact]
    public void paksize_halves_first_dword()
    {
        int size = 64000;
        var handle = GCHandle.Alloc(size, GCHandleType.Pinned);
        try
        {
            Assert.Equal(32000, PalApi.paksize(handle.AddrOfPinnedObject()));
        }
        finally
        {
            handle.Free();
        }
    }

    [Fact]
    public void arrayptr_is_identity()
    {
        Assert.Equal(0x12345678, PalApi.arrayptr(0x12345678));
    }

    [Fact]
    public void cvlong_writes_zero_extended_dword()
    {
        var buf = new byte[4];
        fixed (byte* p = buf)
        {
            var result = PalApi.cvlong((ushort)0x00AB, (IntPtr)p);
            Assert.Equal(0x00AB, result);
            Assert.Equal(0x00ABu, *(uint*)p);
        }
    }

    [Fact]
    public void clsmen_clears_even_word_count()
    {
        var buf = new byte[16];
        for (int i = 0; i < buf.Length; i++) buf[i] = 0xFF;
        fixed (byte* p = buf)
        {
            PalApi.clsmen((IntPtr)p, 4);
        }
        for (int i = 0; i < 8; i++)
            Assert.Equal(0, buf[i]);
    }

    [Fact]
    public void unpak_null_returns_zero()
    {
        Assert.Equal(0, PalApi.unpak(IntPtr.Zero, IntPtr.Zero));
    }

    [Fact]
    public void getbin_extracts_bit()
    {
        var buf = new ushort[1];
        fixed (ushort* p = buf)
        {
            var ret = PalApi.getbin((IntPtr)p, (ushort)0b1010, 1);
            Assert.Equal((IntPtr)p, ret);
            Assert.Equal(1, buf[0]);
            PalApi.getbin((IntPtr)p, (ushort)0b1010, 0);
            Assert.Equal(0, buf[0]);
        }
    }
}
