#nullable disable
using System;
using System.Buffers.Binary;
using System.IO;

namespace PalLib;

/// <summary>
/// A read-only MKF archive: the segmented container the game keeps its
/// pictures, scripts, maps and sounds in.
///
/// Layout (verified against every archive in the retail data):
///
///   +0   u32  end of the offset table, i.e. 4 + 4 * chunks
///   +4   u32  end of chunk 0                            (chunks entries)
///        ...  one end offset per chunk
///   +N        first byte after the last chunk, normally the file length
///
/// Chunk 0 starts at the table end and chunk <c>i &gt; 0</c> starts where chunk
/// <c>i - 1</c> ends, so the file is covered without holes and the count is
/// <c>(header - 4) / 4</c>.  The first dword is <b>not</b> a chunk count: 908 in
/// <c>MAP</c>/<c>GOP</c> reads as 226 chunks, 620 in <c>ABC</c> as 154, and so
/// on.  Because the first entry is a chunk <i>end</i>, the bytes between the
/// table and that entry belong to chunk 0 - in <c>DATA</c> they are the 378-byte
/// word list, in <c>PAT</c> a 1536-byte palette block, in <c>F</c> /
/// <c>FBP</c> / <c>FIRE</c> / <c>RNG</c> / <c>SSS</c> a regular compressed or raw
/// payload.  Reading them as an unused preamble silently drops the first chunk
/// of those libraries.
///
/// <c>MAP</c> and <c>GOP</c> open with an empty chunk 0 (the first entry equals
/// the table end), which keeps chunk numbers aligned with the 1-based map and
/// picture numbering the scripts use.
///
/// Nothing in the container says whether the payload is compressed: that is a
/// property of the archive (<see cref="IsCompressedArchive"/>), and only the six
/// compressed libraries carry the "decoded size in the first dword" header that
/// <see cref="PalApi.unpak(ReadOnlySpan{byte}, Span{byte})"/> expects.
/// </summary>
public sealed class PalArchive
{
    /// <summary>The only libraries whose chunks are unpak-compressed.</summary>
    private static readonly string[] CompressedNames = { "MAP", "ABC", "F", "FBP", "FIRE", "MGO" };

    private readonly byte[] data;
    private readonly int[] starts;
    private readonly int[] ends;

    private PalArchive(byte[] data, int[] starts, int[] ends, bool compressed)
    {
        this.data = data;
        this.starts = starts;
        this.ends = ends;
        Compressed = compressed;
    }

    /// <summary>Number of chunks in the archive.</summary>
    public int ChunkCount => ends.Length;

    /// <summary>True when the chunks go through <c>unpak</c>.</summary>
    public bool Compressed { get; }

    /// <summary>Size of the whole file in bytes.</summary>
    public int Length => data.Length;

    /// <summary>
    /// True for <c>MAP</c>, <c>ABC</c>, <c>F</c>, <c>FBP</c>, <c>FIRE</c> and
    /// <c>MGO</c>; the other libraries store their chunks verbatim.
    /// </summary>
    public static bool IsCompressedArchive(string pathOrName)
    {
        var name = Path.GetFileNameWithoutExtension(pathOrName);

        foreach (var candidate in CompressedNames)
        {
            if (string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Open an MKF file; the compression flag is derived from its name.</summary>
    public static PalArchive Open(string path)
        => Parse(File.ReadAllBytes(path), IsCompressedArchive(path));

    /// <summary>Open an in-memory archive.</summary>
    public static PalArchive FromBytes(ReadOnlySpan<byte> bytes, bool compressed)
        => Parse(bytes.ToArray(), compressed);

    /// <summary>Open an in-memory archive that stores its chunks verbatim.</summary>
    public static PalArchive FromBytes(ReadOnlySpan<byte> bytes)
        => FromBytes(bytes, false);

    private static PalArchive Parse(byte[] data, bool compressed)
    {
        if (data.Length < 8)
            throw new InvalidDataException("The MKF file is shorter than its header.");

        var tableEnd = BinaryPrimitives.ReadUInt32LittleEndian(data);
        if (tableEnd < 8 || tableEnd > (uint)data.Length || (tableEnd - 4) % 4 != 0)
        {
            throw new InvalidDataException(
                $"The MKF offset table claims to end at {tableEnd}, which does not fit a {data.Length}-byte file.");
        }

        var count = (int)((tableEnd - 4) / 4);
        var starts = new int[count];
        var ends = new int[count];

        var start = (int)tableEnd;

        for (var i = 0; i < count; i++)
        {
            var end = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4 + 4 * i));
            if (end > (uint)data.Length)
            {
                throw new InvalidDataException(
                    $"The MKF chunk {i} ends at {end}, past the {data.Length}-byte file.");
            }

            if (end < (uint)start)
            {
                throw new InvalidDataException(
                    $"The MKF chunk {i} ends at {end}, before it starts at {start}.");
            }

            starts[i] = start;
            ends[i] = (int)end;
            start = (int)end;
        }

        return new PalArchive(data, starts, ends, compressed);
    }

    /// <summary>The chunk bytes exactly as stored.</summary>
    public ReadOnlySpan<byte> Raw(int index)
    {
        if ((uint)index >= (uint)ChunkCount)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The archive has {ChunkCount} chunks.");

        return new ReadOnlySpan<byte>(data, starts[index], ends[index] - starts[index]);
    }

    /// <summary>
    /// The chunk in its usable form: a verbatim copy for raw archives, the
    /// <c>unpak</c> result for the six compressed ones.  Zero-length chunks
    /// return an empty array.
    /// </summary>
    public byte[] Decode(int index)
    {
        var chunk = Raw(index);

        if (!Compressed)
            return chunk.ToArray();

        if (chunk.Length < 4)
            return Array.Empty<byte>();

        var size = BinaryPrimitives.ReadUInt32LittleEndian(chunk);
        if (size > int.MaxValue)
            throw new InvalidDataException($"The MKF chunk {index} declares {size} decoded bytes.");

        var output = new byte[(int)size];
        if (output.Length != 0)
            PalApi.unpak(chunk, output);

        return output;
    }
}
