using System;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

public unsafe class PaletteApiTests
{
    [Fact]
    public void corpate_fills_all_256_entries_from_index()
    {
        var table = new byte[768];
        // index 2 → offset 6: RGB 0x11,0x22,0x33
        table[6] = 0x11;
        table[7] = 0x22;
        table[8] = 0x33;
        // noise elsewhere
        table[0] = 0xAA;
        table[3] = 0xBB;

        fixed (byte* p = table)
        {
            var ret = PalApi.corpate(2, (IntPtr)p);
            Assert.Equal(unchecked((short)0x2211), ret); // little-endian ushort at offset 6
        }

        for (var i = 0; i < 256; i++)
        {
            Assert.Equal(0x11, table[i * 3 + 0]);
            Assert.Equal(0x22, table[i * 3 + 1]);
            Assert.Equal(0x33, table[i * 3 + 2]);
        }
    }

    [Fact]
    public void expate_scales_and_zero_count_is_safe()
    {
        var src = new byte[] { 64, 32, 16, 8 };
        var dest = new byte[4];
        fixed (byte* s = src)
        fixed (byte* d = dest)
        {
            Assert.Equal(0, PalApi.expate((IntPtr)d, (IntPtr)s, (ushort)0, (short)64));
            // factor 64 → (v*64)>>6 == v
            var last = PalApi.expate((IntPtr)d, (IntPtr)s, (ushort)4, (short)64);
            Assert.Equal(8, last);
        }
        Assert.Equal(src, dest);

        // factor 32 → half (approximately, integer)
        fixed (byte* s = src)
        fixed (byte* d = dest)
        {
            PalApi.expate((IntPtr)d, (IntPtr)s, (ushort)4, (short)32);
        }
        Assert.Equal(new byte[] { 32, 16, 8, 4 }, dest);
    }

    [Fact]
    public void cvpate_steps_toward_target()
    {
        var dest = new byte[768];
        var src = new byte[768];
        dest[0] = 10;
        src[0] = 20;
        dest[1] = 20;
        src[1] = 10; // current > target → only current--

        fixed (byte* d = dest)
        fixed (byte* s = src)
        {
            PalApi.cvpate((IntPtr)d, (IntPtr)s);
        }

        // current<=target → +2 then -1 → +1 net when not equal
        Assert.Equal(11, dest[0]);
        // current>target → only --
        Assert.Equal(19, dest[1]);
    }

    [Fact]
    public void fupate_repeats_48_byte_block()
    {
        var source = new byte[48 * 4];
        for (var i = 0; i < 48; i++)
            source[48 + i] = (byte)(i + 1); // block at index 1
        var dest = new byte[768];

        fixed (byte* s = source)
        fixed (byte* d = dest)
        {
            var offset = PalApi.fupate(1, (IntPtr)d, (IntPtr)s);
            Assert.Equal(0x30, offset);
        }

        for (var rep = 0; rep < 16; rep++)
        {
            for (var i = 0; i < 48; i++)
                Assert.Equal((byte)(i + 1), dest[rep * 48 + i]);
        }
    }
}
