#nullable disable
using System;
using System.Runtime.InteropServices;

namespace PalLib;

/// <summary>
/// The sprite request list and the per-row span list behind
/// exmap / ntre / putipna / clripna / nipwa.
///
/// Layout of one node (24 bytes here; the 32-bit original used 10):
///
///   +0  u16  length   -- the span width in pixels
///   +8  ptr  data     -- where those pixels come from (a run-length stream for
///                        a sprite span, a source row for a background span)
///   +16 ptr  next     -- the following node, so the whole screen is one list
///
/// Two different arrays use the same shape:
///
///   * the request list (dword_1000E8AD, addtre) holds {x, y, w, sprite}
///     records for one frame; ntre sorts it by y and submits every record;
///   * the span list (built by clripna and rewritten by putipna) is walked by
///     nipwa, which copies the spans back to back into the 320x200 buffer.
///
/// The original bumps a raw pointer (dword_1000E8A5) past the caller's span
/// array whenever a sprite has to split a node.  Writing past a caller buffer
/// is not something a library can do safely, so split-out nodes come from a
/// private pool instead; the chain topology is unchanged.
/// </summary>
internal static unsafe class SpriteTree
{
    // 原 DLL 是 32 位代码，节点 10 字节（u16 len + u32 data + u32 next）。
    // 移植到 x64 后指针是 8 字节，若仍按 10 字节布局写 8 字节指针就会踩坏
    // 相邻节点（请求表的 sprite 指针高 4 字节读到下一条记录的 x/y）。
    // 因此节点改为 {u16 len; pad; IntPtr data; IntPtr next} = 24 字节，
    // 布局仍只在本库内部使用，链表的连接语义与原版一致。
    public const int NodeSize = 24;

    /// <summary>dword_1000E8AD -- room for 256 requests (same cap as the original).</summary>
    public const int MaxRequestBytes = NodeSize * 256;

    /// <summary>Extra nodes handed out when putipna splits a span.</summary>
    private const int NodePoolBytes = NodeSize * 8192;

    private static byte* _requests;
    private static byte* _nodes;
    private static byte* _write;

    /// <summary>dword_1000E8A9 -- bytes currently used by the request list.</summary>
    public static int ByteCount;

    /// <summary>The 2560-byte request area (dword_1000E8AD).</summary>
    public static byte* Requests
    {
        get
        {
            if (_requests == null)
                _requests = (byte*)NativeMemory.AllocZeroed(MaxRequestBytes);

            return _requests;
        }
    }

    private static byte* Pool
    {
        get
        {
            if (_nodes == null)
                _nodes = (byte*)NativeMemory.AllocZeroed(NodePoolBytes);

            return _nodes;
        }
    }

    /// <summary>dword_1000E8A5 -- the bump pointer for split-out span nodes.</summary>
    public static byte* WritePointer
    {
        get => _write != null ? _write : Pool;
        set => _write = value;
    }

    /// <summary>Start a fresh span frame (what clripna's E8A5 = a8 does).</summary>
    public static void ResetNodes() => _write = Pool;

    /// <summary>True when <paramref name="bytes"/> more nodes fit in the pool.</summary>
    public static bool CanWrite(byte* at, int bytes)
        => at >= Pool && at + bytes <= Pool + NodePoolBytes;

    public static ushort Length(byte* node) => *(ushort*)node;

    public static void SetLength(byte* node, int length) => *(ushort*)node = (ushort)length;

    public static IntPtr Data(byte* node) => *(IntPtr*)(node + 8);

    public static void SetData(byte* node, IntPtr data) => *(IntPtr*)(node + 8) = data;

    public static IntPtr Next(byte* node) => *(IntPtr*)(node + 16);

    public static void SetNext(byte* node, IntPtr next) => *(IntPtr*)(node + 16) = next;

    /// <summary>
    /// 【作用】The sprite pointer of a request record.  A request reuses the node
    /// layout ({x, y, w, sprite}), so the pointer sits in the data slot.
    /// </summary>
    public static IntPtr RequestSprite(byte* node) => *(IntPtr*)(node + 8);

    /// <summary>
    /// 【作用】sub_1000361D: the request list sorted ascending by its y field.  The
    /// original swaps three pieces with _InterlockedExchange (x/y, w/pointer
    /// low word, pointer high word), which is a plain 10-byte record swap.
    /// </summary>
    public static void SortRequests(int count)
    {
        if (count <= 1) return;

        var area = Requests;

        for (var i = 0; i < count - 1; i++)
        {
            var left = area + i * NodeSize;

            for (var j = i + 1; j < count; j++)
            {
                var right = area + j * NodeSize;

                // `mov ax, ..; cmp ax, ..; jle` is a signed word compare, so a
                // negative y sorts before every positive one.
                if (*(short*)(left + 2) > *(short*)(right + 2))
                    Swap(left, right);
            }
        }
    }

    private static void Swap(byte* a, byte* b)
    {
        for (var i = 0; i < NodeSize; i++)
        {
            var swap = a[i];
            a[i] = b[i];
            b[i] = swap;
        }
    }
}

/// <summary>
/// The tree / request table entry points exported by PALOLD.DLL.
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】addtre @ 0x10003574: append one request {x, y, w, sprite} to the list.
    /// The original returns the sprite pointer; the list stops accepting
    /// entries once 2560 bytes are used.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static IntPtr addtre(short x, short y, short w, IntPtr sprite)
    {
        var offset = SpriteTree.ByteCount;
        if (offset >= SpriteTree.MaxRequestBytes)
            return IntPtr.Zero;

        var node = SpriteTree.Requests + offset;
        *(short*)(node + 0) = x;
        *(short*)(node + 2) = y;
        *(short*)(node + 4) = w;
        *(IntPtr*)(node + 8) = sprite;

        SpriteTree.ByteCount = offset + SpriteTree.NodeSize;
        return sprite;
    }

    /// <summary>cleartre @ 0x10003683: forget every pending request.</summary>
    public static void cleartre() => SpriteTree.ByteCount = 0;

    /// <summary>
    /// 【作用】ntre @ 0x100035BC: sort the pending requests by y and submit each one
    /// through putipna.  <paramref name="doubleNodes"/> is the original's first
    /// argument: non-zero means the span list uses 20 bytes per row (the
    /// two-node rows clripna writes when the background is shifted).
    /// <paramref name="chain"/> is the span list to draw into.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static int ntre(short doubleNodes, IntPtr chain)
    {
        var count = (byte)((ushort)SpriteTree.ByteCount / SpriteTree.NodeSize);
        int result = count;

        if (count != 0)
        {
            SpriteTree.SortRequests(count);

            var node = SpriteTree.Requests;

            for (var i = 0; i < count; i++, node += SpriteTree.NodeSize)
            {
                var x = *(short*)node;

                // y = request.y - request.w - sprite height: w is the depth
                // offset exmap stored, so this is the top of the sprite.
                var sprite = SpriteTree.RequestSprite(node);
                var y = (short)(*(short*)(node + 2) - *(short*)(node + 4) - *(short*)(sprite + 2));

                result = putipna(x, y, doubleNodes, SpriteBaseY, sprite, chain);
            }
        }

        SpriteTree.ByteCount = 0;
        return result;
    }

    /// <summary>
    /// 【作用】clripna @ 0x1000382A: fill <paramref name="chain"/> with one row node
    /// per screen row, rotating every source row left by
    /// <paramref name="shift"/> pixels (a horizontal wrap of the background).
    /// ///
    /// The rows are taken from <paramref name="source"/> starting at
    /// <paramref name="startRow"/> and wrapping back to row 0, which is the
    /// vertical half of the same wrap.  When <paramref name="shift"/> is 0 each
    /// row is a single node; otherwise every row gets two nodes (the tail that
    /// wraps around) and the caller must pass a non-zero first argument to
    /// <see cref="ntre"/>.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short clripna(int shift, int startRow, int rowCount, int width, int totalRows,
                                IntPtr source, IntPtr chain)
    {
        shift &= 0xFFFF;
        startRow &= 0xFFFF;
        rowCount &= 0xFFFF;
        width &= 0xFFFF;
        totalRows &= 0xFFFF;

        var filled = totalRows - startRow;
        if (filled > rowCount) filled = rowCount;

        var firstLength = (width - shift) & 0xFFFF;
        var secondLength = (320 - firstLength) & 0xFFFF;

        var target = (byte*)chain;
        var rows = (byte*)source;

        var row = rows + shift + width * startRow;

        // [SAFETY] The first loop is entered with `loop`, which decrements
        // before testing, so a zero count spins 2^32 times and writes four
        // billion nodes.  Callers must pass rowCount > 0 and startRow <
        // totalRows; the port writes nothing in that case.
        for (var i = 0; i < filled; i++)
        {
            target = WriteSpan(target, firstLength, (IntPtr)row);
            if (secondLength != 0) target = WriteSpan(target, secondLength, (IntPtr)(row - shift));
            row += width;
        }

        // The tail loop is guarded by a signed word compare of the two counts.
        var remaining = (short)((rowCount - filled) & 0xFFFF);
        row = rows;

        for (var i = 0; i < remaining; i++)
        {
            target = WriteSpan(target, firstLength, (IntPtr)(row + shift));
            if (secondLength != 0) target = WriteSpan(target, secondLength, (IntPtr)row);
            row += width;
        }

        // dword_1000E8A5 = a8 in the original: split-out nodes followed the
        // caller's array.  The pool keeps the same semantics without writing
        // past it.
        SpriteTree.ResetNodes();

        // word_1000E89F = 0: the background wrap is not a ripple.
        Ripple.Enabled = false;

        return (short)filled;
    }

    private static byte* WriteSpan(byte* target, int length, IntPtr data)
    {
        *(ushort*)(target + 0) = (ushort)length;
        *(IntPtr*)(target + 8) = data;
        target += SpriteTree.NodeSize;
        *(IntPtr*)(target - 8) = (IntPtr)target;
        return target;
    }

    /// <summary>
    /// 【作用】putipna @ 0x10003907: overlay one run-length sprite on the span list.
    /// ///
    /// <paramref name="x"/>, <paramref name="y"/> is the sprite origin,
    /// <paramref name="doubleNodes"/> selects the 10- or 20-byte row stride,
    /// <paramref name="spriteBaseY"/> is the line below which nothing is drawn
    /// (exmyll) and <paramref name="chain"/> is the span list base.
    /// ///
    /// Every row of the sprite is decoded into runs; each run replaces the
    /// matching part of the row's span, splitting the node it lands in and
    /// dropping the nodes it covers completely.
    /// </summary>
    /// <returns>【返回值】见实现与原版约定。</returns>
    public static short putipna(short x, short y, short doubleNodes, short spriteBaseY,
                                IntPtr sprite, IntPtr chain)
    {
        var write = SpriteTree.WritePointer;
        var words = (ushort*)sprite;

        var width = (short)words[0];
        if (width <= 0) return width;

        var fullHeight = (short)words[1];
        if (fullHeight <= 0) return fullHeight;

        var source = (byte*)(words + 2);
        var stride = SpriteTree.NodeSize << (doubleNodes != 0 ? 1 : 0);
        short leftSkip = 0;
        var rows = fullHeight;

        if (y < 0)
        {
            var above = (short)-y;
            rows = (short)(fullHeight + y);

            // ax still holds the header height on this exit, so that is the
            // value the original returns when the sprite is entirely above.
            if (rows <= 0) return fullHeight;

            y = 0;

            // Skip whole rows: consume run lengths until width*above pixels
            // have been walked.  The original keeps the product in 16 bits.
            var pixels = (ushort)(width * above);

            while (true)
            {
                var command = *source++;
                var run = command & 0x7F;

                if ((command & 0x80) == 0) source += run;

                var done = pixels <= run;
                pixels = (ushort)(pixels - run);

                if (done) break;
            }
        }

        // Bottom clip.  The listing computes y + rows - base once and keeps it
        // in ax, so both early exits below return it (also when it is <= 0).
        var edge = (short)(y + rows - spriteBaseY);
        if (edge > 0)
        {
            rows = (short)(rows - edge);
            if (rows <= 0) return edge;
        }

        // The listing returns whatever is left in ax when the row loop ends, so
        // the value is only meaningful as a side effect.  Every point where the
        // original writes ax is mirrored below; the last write wins.
        short lastAx = 0;

        if (x < 0)
        {
            var shift = (short)-x;
            leftSkip = shift;
            width = (short)(width - shift);
            if (width <= 0) return edge;

            // The listing leaves arg_0 negative; the row loop always starts
            // from the skip walk in that case, so a plain 0 is equivalent.
            x = 0;
        }

        short literal = 0;
        var row = (int)y;

        while (true)
        {
            short nodeX = 0;
            short remaining = width;
            var node = (byte*)chain + (ushort)(stride * row);
            short currentX = x;
            var skip = leftSkip;

            if (skip != 0)
            {
                // Drop the pixels left of x = 0.  Runs pass through, literals
                // are walked over -- except the one the left edge cuts into,
                // whose tail is drawn from the start of its data.
                for (;;)
                {
                    var command = *source++;
                    var run = (short)(command & 0x7F);

                    if ((command & 0x80) == 0)
                    {
                        source += run;
                        skip = (short)(skip - run);

                        if (skip > 0) continue;

                        if (skip < 0)
                        {
                            // Overshot into the literal: step back to its first
                            // visible pixel and draw the tail from there.
                            source += skip;
                            currentX = 0;
                            literal = (short)-skip;
                            goto HaveLiteral;
                        }

                        // The literal ends exactly on the left edge.
                        currentX = 0;
                        goto ReadRun;
                    }

                    skip = (short)(skip - run);
                    if (skip > 0) continue;

                    // A transparent run crossing the edge: the part right of x
                    // = 0 counts against the row width.
                    currentX = (short)-skip;
                    remaining = (short)(remaining - currentX);

                    if (remaining > 0) goto ReadRun;

                    // ax was loaded with the run length before the walk.
                    lastAx = run;
                    goto NextRow;
                }
            }

        ReadRun:
            for (;;)
            {
                var command = *source++;
                var run = (short)(command & 0x7F);

                if ((command & 0x80) != 0)
                {
                    currentX = (short)(currentX + run);
                    lastAx = run;

                    if (remaining <= run) goto NextRow;
                    remaining = (short)(remaining - run);
                    continue;
                }

                literal = run;
                break;
            }

        HaveLiteral:
            if (currentX >= 320)
            {
                // The whole run sits right of the screen; skip its data.
                lastAx = currentX;
                source += literal;
                currentX = (short)(currentX + literal);

                if (remaining <= literal) goto NextRow;
                remaining = (short)(remaining - literal);
                goto ReadRun;
            }

            if (!SpriteTree.CanWrite(write, 2 * SpriteTree.NodeSize))
            {
                // The original has no such guard: it keeps appending nodes past
                // the end of the caller's array.  Stop at the pool edge instead
                // and leave the rows that were already written in place.
                goto Finish;
            }

            var spanEnd = (short)(currentX + literal - 1);
            short previousEnd;

            // Find the node that covers currentX.  Nodes are contiguous, so
            // each one starts one pixel after the previous one ends.
            while (true)
            {
                previousEnd = (short)(*(ushort*)node + nodeX - 1);
                if (previousEnd >= currentX) break;

                node = (byte*)SpriteTree.Next(node);
                nodeX = (short)(previousEnd + 1);
            }

            var nodeLength = (short)*(ushort*)node;

            if (currentX <= nodeX)
            {
                // The sprite starts at (or before) this node's start: the node
                // itself becomes the sprite span.
                var after = SpriteTree.Next(node);
                var oldData = SpriteTree.Data(node);

                SpriteTree.SetLength(node, literal);
                SpriteTree.SetData(node, (IntPtr)source);
                var link = node + 16;

                if (previousEnd > spanEnd)
                {
                    SpriteTree.SetNext(node, (IntPtr)write);
                    SpriteTree.SetLength(write, nodeLength - literal);
                    SpriteTree.SetData(write, (IntPtr)((byte*)oldData + literal));
                    SpriteTree.SetNext(write, after);

                    node = write;
                    write += SpriteTree.NodeSize;
                }
                else if (previousEnd < spanEnd)
                {
                    if (spanEnd >= 320)
                    {
                        SpriteTree.SetLength(node, 320 - currentX);
                        SpriteTree.SetNext(node, (IntPtr)((byte*)chain + (ushort)(stride * (row + 1))));
                        node += SpriteTree.NodeSize;
                    }
                    else
                    {
                        // Absorb the following nodes; the sprite covers them.
                        while (true)
                        {
                            node = (byte*)after;
                            after = SpriteTree.Next((byte*)after);

                            var start = previousEnd;
                            previousEnd = (short)(*(ushort*)node + previousEnd);

                            if (previousEnd < spanEnd) continue;

                            if (previousEnd > spanEnd)
                            {
                                *(IntPtr*)link = (IntPtr)node;

                                var consumed = (short)(spanEnd - start);
                                SpriteTree.SetLength(node, *(ushort*)node - consumed);
                                SpriteTree.SetData(node, (IntPtr)((byte*)SpriteTree.Data(node) + consumed));
                            }
                            else
                            {
                                *(IntPtr*)link = after;
                                node = (byte*)after;
                            }

                            break;
                        }
                    }
                }
                else
                {
                    node = (byte*)after;
                }
            }
            else
            {
                // The sprite starts inside this node: keep the left part as a
                // shortened node and chain the sprite span after it.
                SpriteTree.SetLength(node, currentX - nodeX);

                var after = SpriteTree.Next(node);
                SpriteTree.SetNext(node, (IntPtr)write);

                var span = write;
                SpriteTree.SetLength(span, literal);
                SpriteTree.SetData(span, (IntPtr)source);
                write += SpriteTree.NodeSize;

                if (previousEnd > spanEnd)
                {
                    SpriteTree.SetNext(span, (IntPtr)write);
                    SpriteTree.SetLength(write, previousEnd - spanEnd);

                    var offset = (short)(literal + currentX - nodeX);
                    SpriteTree.SetData(write, (IntPtr)((byte*)SpriteTree.Data(node) + offset));
                    SpriteTree.SetNext(write, after);

                    node = write;
                    write += SpriteTree.NodeSize;
                }
                else if (previousEnd < spanEnd)
                {
                    if (spanEnd >= 320)
                    {
                        SpriteTree.SetLength(span, 320 - currentX);
                        SpriteTree.SetNext(span, (IntPtr)((byte*)chain + (ushort)(stride * (row + 1))));
                    }
                    else
                    {
                        while (true)
                        {
                            node = (byte*)after;
                            after = SpriteTree.Next((byte*)after);

                            var start = (short)(previousEnd + 1);
                            previousEnd = (short)(*(ushort*)node + previousEnd);

                            if (previousEnd < spanEnd) continue;

                            if (previousEnd > spanEnd)
                            {
                                SpriteTree.SetNext(span, (IntPtr)node);

                                var consumed = (short)(literal + currentX - start);
                                SpriteTree.SetLength(node, *(ushort*)node - consumed);
                                SpriteTree.SetData(node, (IntPtr)((byte*)SpriteTree.Data(node) + consumed));
                            }
                            else
                            {
                                node = (byte*)after;
                                SpriteTree.SetNext(span, after);
                            }

                            break;
                        }
                    }
                }
                else
                {
                    node = (byte*)after;
                    SpriteTree.SetNext(span, after);
                }
            }

            currentX = (short)(currentX + literal);
            nodeX = (short)(spanEnd + 1);
            source += literal;

            // `mov ax, [var_12]; inc ax` -- ax ends up one past the span.
            lastAx = currentX;

            var rowDone = remaining <= literal;
            remaining = (short)(remaining - literal);

            if (rowDone) goto NextRow;
            goto ReadRun;

        NextRow:
            row++;

            if (--rows == 0) break;
        }

    Finish:
        SpriteTree.WritePointer = write;

        // This is the listing's ax on exit, not a status code: it is whatever
        // the last run/literal walk happened to leave in the register.
        return lastAx;
    }
}
