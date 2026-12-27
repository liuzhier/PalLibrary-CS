using System;
using System.IO;
using PalLib;
using Xunit;

namespace PalLibrary.Tests;

/// <summary>
/// 六个压缩库全量 Decode（有游戏数据时）。无数据则跳过。
/// </summary>
public class CompressedArchiveBatchTests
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

    public static TheoryData<string, int> Archives => new()
    {
        { "MAP.MKF", 100 },
        { "ABC.mkf", 100 },
        { "MGO.mkf", 500 },
        { "F.MKF", 10 },
        { "FIRE.MKF", 40 },
        { "FBP.MKF", 70 },
    };

    [Theory]
    [MemberData(nameof(Archives))]
    public void every_nonempty_chunk_decodes_to_declared_size(string fileName, int minNonEmpty)
    {
        var path = GamePath(fileName);
        if (path == null)
            return;

        var archive = PalArchive.Open(path);
        Assert.True(archive.Compressed, fileName);

        var decoded = 0;
        for (var i = 0; i < archive.ChunkCount; i++)
        {
            var raw = archive.Raw(i);
            if (raw.Length == 0)
                continue;

            Assert.True(raw.Length >= 4, $"{fileName}[{i}] too short");
            var declared = BitConverter.ToInt32(raw);
            Assert.True(declared >= 0, $"{fileName}[{i}] negative declared {declared}");

            var output = archive.Decode(i);
            Assert.Equal(declared, output.Length);
            decoded++;
        }

        Assert.True(decoded >= minNonEmpty, $"{fileName}: expected >= {minNonEmpty} non-empty, got {decoded}");
    }
}
