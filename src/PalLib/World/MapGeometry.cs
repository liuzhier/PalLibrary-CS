#nullable disable
using System;

namespace PalLib;

/// <summary>
/// Map-cell queries and the tile-to-sprite walk exported by PALOLD.DLL
/// (exrij, exgm1, exgm2, exgop, exbb, extf, ffxy, rhrff, exmyll, vmap, exmap).
///
/// All of these operate on caller-owned map buffers: nothing here owns state
/// except exmyll (the global sprite base Y) and the sprite requests exmap
/// appends through addtre.
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>word_1000E899 -- sprite base Y used by ntre/putipna.</summary>
    internal static short SpriteBaseY;

    /// <summary>exmyll @ 0x1000368E.</summary>
    public static short exmyll(short value)
    {
        SpriteBaseY = value;
        return value;
    }

    /// <summary>
    /// 【作用】exrij @ 0x10003278: convert pixel coordinates into a cell coordinate
    /// plus the overlap flag (the diagonal half-cell case).
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short exrij(IntPtr overlap, IntPtr cellX, IntPtr cellY)
    {
        var px = *(short*)cellX;
        var py = *(short*)cellY;

        short cx;
        short cy;
        short diagonal = 0;

        if (px < 0 || py < 0)
        {
            cx = 0;
            cy = 0;
        }
        else
        {
            cx = (short)((ushort)px >> 5);
            var fx = px & 0x1F;

            cy = (short)((ushort)py >> 4);
            var fy = py & 0x0F;

            var mixed = fx + 2 * fy;
            if (mixed >= 16)
            {
                if (mixed >= 48)
                {
                    cx++;
                    cy++;
                }
                else if (2 * fy + 32 - fx >= 16)
                {
                    if (2 * fy + 32 - fx >= 48) cy++;
                    else diagonal = 1;
                }
                else
                {
                    cx++;
                }
            }
        }

        if (cx > 63) cx = 63;
        if (cy > 127) cy = 127;

        *(short*)cellX = cx;
        *(short*)cellY = cy;
        *(short*)overlap = diagonal;
        return diagonal;
    }

    /// <summary>
    /// 【作用】exgm1 @ 0x100031A5: read the u16 map cell at (x,y) after the exrij
    /// correction and report whether bit 0x2000 is set (0 = set, 0xFFFF = clear).
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short exgm1(short x, ushort y, IntPtr map, IntPtr output)
    {
        var cellX = x;
        var cellY = (short)y;
        short diagonal;
        exrij((IntPtr)(&diagonal), (IntPtr)(&cellX), (IntPtr)(&cellY));

        // xchg ah, al: the cell index is stored with its two bytes exchanged.
        var swapped = (int)(ushort)(((ushort)cellY << 8) | ((ushort)cellY >> 8));
        var index = 2 * (diagonal + diagonal + 4 * cellX + swapped) & 0xFFFF;

        var value = (short)(*(ushort*)((byte*)map + index) & 0x2000);
        if (value != 0) value = -1;

        var result = (short)~value;
        *(short*)output = result;
        return result;
    }

    private static short Abs16(short value) => value < 0 ? (short)-value : value;

    /// <summary>
    /// The sprite number stored in one map word: the listing masks with 0x10FF
    /// and then does <c>BYTE1(v) &gt;&gt;= 4</c>, which keeps the low byte and
    /// moves bit 12 into bit 8.  Sprite 0 is "nothing here".
    /// </summary>
    private static int MapSpriteIndex(ushort cell)
    {
        var value = cell & 0x10FF;
        return (value & 0xFF) | ((value & 0x1000) >> 4);
    }

    /// <summary>
    /// Sprite table lookup: word at table + 2*index is itself an offset from the
    /// table base, and the sprite header starts at table + 2*that.
    /// </summary>
    private static IntPtr MapSprite(IntPtr spriteTable, int index)
    {
        var bytes = (byte*)spriteTable;
        return (IntPtr)(bytes + 2 * *(ushort*)(bytes + 2 * index));
    }

    /// <summary>
    /// 【作用】exgm2 @ 0x10003210: find the first of <paramref name="count"/> 32-byte
    /// records (skipping record <paramref name="skip"/>) that is close enough
    /// (distance &lt; 16) and still active (record[6] &gt; 1).  On a hit
    /// *output is cleared and 0 is returned.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short exgm2(ushort count, short skip, short x, short y, IntPtr records, IntPtr output)
    {
        short index = 0;
        short distance = 0;

        if (count == 0) return distance;

        var record = (short*)records;
        var remaining = (int)count;

        while (true)
        {
            index++;
            if (index != skip && record[6] > 1)
            {
                distance = (short)(Abs16((short)(record[1] - x)) + 2 * Abs16((short)(record[2] - y)));
                if (distance < 16) break;
            }

            record += 16;
            if (--remaining == 0) return distance;
        }

        *(short*)output = 0;
        return 0;
    }

    /// <summary>exgop @ 0x10003154: the two sprite indices of one map cell.</summary>
    public static short exgop(IntPtr map, short x, short y, ushort cell, IntPtr lower, IntPtr upper)
    {
        // xchg ah, al: the cell index is stored with its two bytes exchanged.
        var swapped = (int)(ushort)(((ushort)cell << 8) | ((ushort)cell >> 8));
        var offset = 2 * (2 * x + 4 * y + swapped) & 0xFFFF;

        var first = MapSpriteIndex(*(ushort*)((byte*)map + offset));
        var second = MapSpriteIndex(*(ushort*)((byte*)map + offset + 2));

        *(int*)lower = first;
        *(int*)upper = second;
        return (short)second;
    }

    /// <summary>
    /// 【作用】exbb @ 0x10003363: depth test.  Writes bit 1/2 into the depth byte at
    /// map cell (x,y,cell) when the computed depth reaches the threshold.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short exbb(short threshold, short x, ushort y, ushort cell, IntPtr depthBuffer, IntPtr tail)
    {
        var index = (ushort)(x + 2 * (y + (cell << 6)));
        var target = (byte*)tail + index;

        // The listing doubles ax twice, so the probe offset is 4*index taken
        // modulo 64K, not the full 32-bit product.
        var probe = (byte*)depthBuffer + (ushort)(4 * index) + 1;

        var packed = (short)((probe[0] & 0x0F) | ((probe[2] & 0x0F) << 8));

        // ax when the two branches are both skipped is 4*index, the offset the
        // listing computed for the depth probe; each branch overwrites it.
        short result = (short)(4 * index);
        if ((packed & 0x0F) != 0)
        {
            result = (short)(8 * x + 16 * (cell + (packed & 0x0F)) + 8);
            if (result >= threshold) *target |= 1;
        }

        if (((packed >> 8) & 0x0F) != 0)
        {
            result = (short)(8 * x + 16 * (cell + ((packed >> 8) & 0x0F)) + 8);
            if (result >= threshold) *target |= 2;
        }

        return result;
    }

    /// <summary>
    /// 【作用】extf @ 0x100037E0: direction index from the two slopes, looked up in
    /// byte_1000E890 (0x1000E890).  Index 4 has no table entry and leaves the
    /// output untouched, exactly like the original.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short extf(IntPtr output, short x, short y)
    {
        int index;

        if (y != 0) index = y > 0 ? 6 : 0;
        else index = 3;

        if (x != 0)
        {
            if (x >= 0) index += 2;
        }
        else
        {
            index += 1;
        }

        short result = 0;
        if (index != 4)
        {
            result = Tables.ExtfDirection[index];
            *(short*)output = result;
        }

        return result;
    }

    /// <summary>ffxy @ 0x1000352B: clamp a point into [0,maxX] x [0,maxY].</summary>
    public static short ffxy(IntPtr x, IntPtr y, short maxX, short maxY)
    {
        var vx = *(short*)x;
        var vy = *(short*)y;

        if (vx < 0) vx = 0;
        if (vx > maxX) vx = maxX;
        if (vy < 0) vy = 0;
        if (vy > maxY) vy = maxY;

        *(short*)x = vx;
        *(short*)y = vy;
        return vx;
    }

    /// <summary>rhrff @ 0x100037BA: shift five 6-byte records one slot right.</summary>
    public static short rhrff(IntPtr basePtr)
    {
        var p = (byte*)basePtr + 18;
        short result = 0;

        for (var i = 0; i < 4; i++)
        {
            *(int*)(p + 6) = *(int*)p;
            result = *(short*)(p + 4);
            *(short*)(p + 10) = result;
            p -= 6;
        }

        return result;
    }

    /// <summary>
    /// 【作用】vmap @ 0x1000369F: walk <paramref name="layers"/>+13 rows of map cells,
    /// two rows per pass, and put each cell's sprite (two layers deep) at the
    /// isometric position the listing computes.
    /// ///
    /// The passes run 11 columns x 2 bands x (layers+13) rows; every step is a
    /// 16-bit accumulator in the original, so the coordinates wrap there too.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static int vmap(short x, ushort y, short layers, IntPtr map, IntPtr spriteTable, IntPtr dest)
    {
        short rowStep;
        short colStep;

        if (layers != 0)
        {
            rowStep = -32;
            colStep = -16;
        }
        else
        {
            rowStep = -16;
            colStep = -8;
        }

        var result = 0;
        var outer = (ushort)(layers + 13);

        do
        {
            short band = 0;
            short bandCount = 2;

            do
            {
                var screenX = (short)(rowStep + 16 * band);
                var cellX = x;

                short column = 11;
                do
                {
                    var cellOffset = (ushort)(4 * (band + 2 * (cellX + (y << 6))));
                    var cellAddr = (byte*)map + cellOffset;

                    var second = *(ushort*)(cellAddr + 2);

                    var first = MapSpriteIndex(*(ushort*)cellAddr);
                    result = SpriteBlitter.Put(screenX, colStep, MapSprite(spriteTable, first), dest, 0, 0);

                    var upper = second & 0x10FF;
                    if (upper != 0)
                    {
                        upper = (upper & 0xFF) | ((upper & 0x1000) >> 4);
                        result = SpriteBlitter.Put(screenX, colStep, MapSprite(spriteTable, upper - 1), dest, 0, 0);
                    }

                    screenX = (short)(screenX + 32);
                    cellX++;
                    column--;
                }
                while (column != 0);

                colStep = (short)(colStep + 8);
                band++;
                bandCount--;
            }
            while (bandCount != 0);

            y = (ushort)(y + 1);
            outer--;
        }
        while (outer != 0);

        return result;
    }

    /// <summary>
    /// 【作用】exmap @ 0x100033F2: turn the 0x4000-byte mask into sprite requests (two
    /// bits per cell), positioned relative to the camera.  The requests are
    /// appended to the tree; ntre later submits them.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static byte exmap(short cameraX, short cameraY, IntPtr map, IntPtr mask, IntPtr spriteTable)
    {
        var p = (byte*)mask;
        var remaining = 0x4000;
        byte result = 0;

        while (true)
        {
            do
            {
                if (remaining == 0) break;
                result = *p++;
                remaining--;
            }
            while (result == 0);

            if (remaining == 0) break;

            var index = (int)(p - (byte*)mask - 1);
            var cellIndex = (ushort)index;
            var parity = index & 1;

            var screenY = 8 * (parity + 2 * (cellIndex >> 7)) - cameraY + 7;
            var screenX = 16 * (parity + 2 * ((cellIndex >> 1) & 0x3F)) - cameraX - 16;

            var cellAddr = (byte*)map + 4 * index;

            if ((*(p - 1) & 1) != 0)
            {
                var sprite = MapSprite(spriteTable, MapSpriteIndex(*(ushort*)cellAddr));
                var offset = 8 * (*(cellAddr + 1) & 0x0F);

                addtre((short)screenX, (short)(offset + screenY), (short)offset, sprite);
            }

            if ((*(p - 1) & 2) != 0)
            {
                var upper = MapSpriteIndex(*(ushort*)(cellAddr + 2));

                // [SAFETY] the listing indexes the table with (upper - 1) even
                // when upper is 0, i.e. reads the word in front of the table;
                // such a cell has no upper sprite, so no request is appended.
                if (upper != 0)
                {
                    var sprite = MapSprite(spriteTable, upper - 1);
                    var offset = 8 * (*(cellAddr + 3) & 0x0F);

                    addtre((short)screenX, (short)(offset + 1 + screenY), (short)(offset + 1), sprite);
                }
            }
        }

        return result;
    }
}
