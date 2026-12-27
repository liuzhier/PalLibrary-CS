using System;
using System.IO;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

public class PalArchiveTests
{
    private static string GamePath(string name)
    {
        var candidates = new[]
        {
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "game", name)),
            Path.GetFullPath(Path.Combine("/home/workdir/artifacts/game", name)),
            Path.Combine(Environment.GetEnvironmentVariable("PAL_GAME_PATH") ?? "", name),
        };
        foreach (var c in candidates)
        {
            if (!string.IsNullOrEmpty(c) && File.Exists(c))
                return c;
        }
        return null;
    }

    [Fact]
    public void is_compressed_archive_by_name()
    {
        Assert.True(PalArchive.IsCompressedArchive("FIRE.MKF"));
        Assert.True(PalArchive.IsCompressedArchive("fbp.mkf"));
        Assert.False(PalArchive.IsCompressedArchive("DATA.MKF"));
        Assert.False(PalArchive.IsCompressedArchive("PAT.MKF"));
    }

    [Fact]
    public void open_data_mkf_if_present()
    {
        var path = GamePath("DATA.MKF");
        if (path == null)
            return;

        var archive = PalArchive.Open(path);
        Assert.False(archive.Compressed);
        Assert.True(archive.ChunkCount > 0);
        var chunk0 = archive.Raw(0);
        Assert.True(chunk0.Length > 0);
    }

    [Fact]
    public void open_fire_decode_chunk19_if_present()
    {
        var path = GamePath("FIRE.MKF");
        if (path == null)
            return;

        var archive = PalArchive.Open(path);
        Assert.True(archive.Compressed);
        Assert.True(archive.ChunkCount > 19);

        var packed = archive.Raw(19);
        var declared = BitConverter.ToInt32(packed);
        var decoded = archive.Decode(19);
        Assert.Equal(declared, decoded.Length);

        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "fire_chunk19.bin");
        if (File.Exists(fixture))
            Assert.Equal(File.ReadAllBytes(fixture), packed.ToArray());
    }
}
