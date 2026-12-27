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
    /// <summary>
    /// 【作用】设置/返回全局精灵基线 Y（exmyll）。
    /// </summary>
    /// <param name="value">新的基线 Y。</param>
    /// <returns>【返回值】写入后的值。</returns>
    public static short exmyll(short value)
    {
        SpriteBaseY = value;
        return value;
    }

    /// <summary>
    /// 【作用】像素坐标转地图格子坐标（exrij @ 0x10003278）。
    /// </summary>
    /// <param name="overlap">重叠标志输出。</param>
    /// <param name="cellX">格子 X 输出。</param>
    /// <param name="cellY">格子 Y 输出。</param>
    /// <returns>【返回值】原版 short 结果。</returns>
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
    /// 【作用】读取地图 (x,y) 处 u16 格子（exgm1 @ 0x100031A5）。
    /// </summary>
    /// <param name="x">像素/格子 X。</param>
    /// <param name="y">Y。</param>
    /// <param name="map">地图缓冲。</param>
    /// <param name="output">写出格子值。</param>
    /// <returns>【返回值】读到的格子相关 short。</returns>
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
    /// 【作用】在 32 字节记录表中查找首条匹配（exgm2 @ 0x10003210）。
    /// </summary>
    /// <param name="count">记录数。</param>
    /// <param name="skip">跳过。</param>
    /// <param name="x">X。</param>
    /// <param name="y">Y。</param>
    /// <param name="records">记录表。</param>
    /// <param name="output">输出。</param>
    /// <returns>【返回值】匹配下标或原版约定值。</returns>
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
    /// <summary>
    /// 【作用】取地图格的上下层精灵索引（exgop @ 0x10003154）。
    /// </summary>
    /// <param name="map">地图。</param>
    /// <param name="x">X。</param>
    /// <param name="y">Y。</param>
    /// <param name="cell">格子索引（字节交换存储）。</param>
    /// <param name="lower">下层索引输出。</param>
    /// <param name="upper">上层索引输出。</param>
    /// <returns>【返回值】上层索引（short）。</returns>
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
    /// 【作用】深度测试，达阈值时写 depth 字节 bit（exbb @ 0x10003363）。
    /// </summary>
    /// <param name="threshold">深度阈值。</param>
    /// <param name="x">X。</param>
    /// <param name="y">Y。</param>
    /// <param name="cell">格。</param>
    /// <param name="depthBuffer">深度缓冲。</param>
    /// <param name="tail">尾部参数。</param>
    /// <returns>【返回值】原版 short 结果。</returns>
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
    /// 【作用】由两斜率查方向索引（extf @ 0x100037E0）。
    /// </summary>
    /// <param name="output">方向输出。</param>
    /// <param name="x">Δx。</param>
    /// <param name="y">Δy。</param>
    /// <returns>【返回值】方向索引。</returns>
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
    /// <summary>
    /// 【作用】将坐标钳制到 [0,max]（ffxy）。
    /// </summary>
    /// <param name="x">X 指针（就地）。</param>
    /// <param name="y">Y 指针（就地）。</param>
    /// <param name="maxX">X 上限。</param>
    /// <param name="maxY">Y 上限。</param>
    /// <returns>【返回值】原版 short。</returns>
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
    /// <summary>
    /// 【作用】从基址读取相关半字/标志（rhrff）。
    /// </summary>
    /// <param name="basePtr">基址。</param>
    /// <returns>【返回值】读到的 short。</returns>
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
    /// 【作用】遍历地图行并将可见格转为绘制（vmap @ 0x1000369F）。
    /// </summary>
    /// <param name="x">相机/起点 X。</param>
    /// <param name="y">Y。</param>
    /// <param name="layers">层数相关。</param>
    /// <param name="map">地图。</param>
    /// <param name="spriteTable">精灵表。</param>
    /// <param name="dest">目标。</param>
    /// <returns>【返回值】处理计数或原版 int。</returns>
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
    /// 【作用】将 0x4000 字节 mask 转为精灵请求并入树（exmap @ 0x100033F2）。
    /// </summary>
    /// <param name="cameraX">相机 X。</param>
    /// <param name="cameraY">相机 Y。</param>
    /// <param name="map">地图。</param>
    /// <param name="mask">遮罩。</param>
    /// <param name="spriteTable">精灵表。</param>
    /// <returns>【返回值】原版 byte 结果。</returns>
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
