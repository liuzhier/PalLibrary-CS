using System;
using System.IO;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

/// <summary>
/// 对零售 FBP.MKF 全部非空块 Decode；无游戏数据时跳过。
/// </summary>
public class FbpBatchTests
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
    public void fbp_every_nonempty_chunk_decodes_to_declared_size()
    {
        var path = GamePath("FBP.MKF");
        if (path == null)
            return;

        var archive = PalArchive.Open(path);
        Assert.True(archive.Compressed);

        var decoded = 0;
        for (var i = 0; i < archive.ChunkCount; i++)
        {
            var raw = archive.Raw(i);
            if (raw.Length == 0)
                continue;

            Assert.True(raw.Length >= 4, $"chunk {i} too short");
            var declared = BitConverter.ToInt32(raw);
            Assert.True(declared >= 0 && declared <= 64000 * 4, $"chunk {i} declared {declared}");

            var output = archive.Decode(i);
            Assert.Equal(declared, output.Length);
            decoded++;
        }

        Assert.True(decoded >= 70, $"expected most FBP chunks non-empty, got {decoded}");
    }

    [Fact]
    public void fire_sample_chunks_decode()
    {
        var path = GamePath("FIRE.MKF");
        if (path == null)
            return;

        var archive = PalArchive.Open(path);
        foreach (var i in new[] { 0, 19, 31, archive.ChunkCount - 1 })
        {
            if ((uint)i >= (uint)archive.ChunkCount)
                continue;
            var raw = archive.Raw(i);
            if (raw.Length < 4)
                continue;
            var declared = BitConverter.ToInt32(raw);
            var output = archive.Decode(i);
            Assert.Equal(declared, output.Length);
        }
    }
}
