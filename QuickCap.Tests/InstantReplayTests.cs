using System.IO;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

public sealed class InstantReplayTests : IDisposable
{
    private readonly string _tempDir;

    public InstantReplayTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "QuickCapReplayTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void SelectOrderedReplaySegments_RespectsWrapOrderAndExcludesInProgressLastSegment()
    {
        var baseTime = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        // Simulate ring-buffer wrap: seg 005..007 written earlier, then wrapped to 000..002 (002 is newest active)
        var specs = new[]
        {
            ("replay_005.ts", baseTime.AddSeconds(0), 2048),
            ("replay_006.ts", baseTime.AddSeconds(2), 2048),
            ("replay_007.ts", baseTime.AddSeconds(4), 2048),
            ("replay_000.ts", baseTime.AddSeconds(6), 2048),
            ("replay_001.ts", baseTime.AddSeconds(8), 2048),
            ("replay_002.ts", baseTime.AddSeconds(10), 2048), // active segment being written -> excluded
            ("replay_003.ts", baseTime.AddSeconds(12), 0)     // empty -> ignored
        };

        var files = new List<FileInfo>();
        foreach (var (name, ts, size) in specs)
        {
            string path = Path.Combine(_tempDir, name);
            File.WriteAllBytes(path, new byte[size]);
            File.SetLastWriteTimeUtc(path, ts);
            files.Add(new FileInfo(path));
        }

        // Tie-breaker test: replay_004 and replay_005 sharing same timestamp
        var selected = InstantReplayService.SelectOrderedReplaySegments(files, maxSegments: 4);

        Assert.Equal(4, selected.Count);
        Assert.Equal(new[] { "replay_006.ts", "replay_007.ts", "replay_000.ts", "replay_001.ts" }, selected.Select(f => f.Name));
    }

    [Fact]
    public void SelectOrderedReplaySegments_TieBreaksEqualTimestampsBySegmentIndex()
    {
        var sameTime = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        foreach (string name in new[] { "replay_002.ts", "replay_000.ts", "replay_001.ts", "replay_003.ts" })
        {
            string path = Path.Combine(_tempDir, name);
            File.WriteAllBytes(path, new byte[1024]);
            File.SetLastWriteTimeUtc(path, sameTime);
        }

        var files = new DirectoryInfo(_tempDir).GetFiles("replay_*.ts");
        var selected = InstantReplayService.SelectOrderedReplaySegments(files, maxSegments: 10);

        Assert.Equal(new[] { "replay_000.ts", "replay_001.ts", "replay_002.ts" }, selected.Select(f => f.Name));
    }

    [Fact]
    public void ShouldAllowRestart_StopsInfiniteCrashLoopAndResetsAfterSustainedUptime()
    {
        // Crash 1 (<30s uptime) -> allowed, count=1
        Assert.True(InstantReplayService.ShouldAllowRestart(0, 2.0, out int next1));
        Assert.Equal(1, next1);

        // Crash 2 (<30s uptime) -> allowed, count=2
        Assert.True(InstantReplayService.ShouldAllowRestart(next1, 5.0, out int next2));
        Assert.Equal(2, next2);

        // Crash 3 (<30s uptime) -> blocked to prevent infinite loop
        Assert.False(InstantReplayService.ShouldAllowRestart(next2, 5.0, out int next3));
        Assert.Equal(2, next3);

        // Sustained uptime (>=30s) resets counter even if previous restarts reached 2
        Assert.True(InstantReplayService.ShouldAllowRestart(2, 30.0, out int nextAfterLongRun));
        Assert.Equal(1, nextAfterLongRun);
    }
}
