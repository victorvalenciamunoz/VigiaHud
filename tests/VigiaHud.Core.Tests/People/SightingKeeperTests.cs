using VigiaHud.Core.Logging;
using VigiaHud.Core.People;
using VigiaHud.Core.Tests.Support;
using VigiaHud.Core.Watch;

namespace VigiaHud.Core.Tests.People;

public sealed class SightingKeeperTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "vigiahud-tests", Guid.NewGuid().ToString("N"));
    private readonly MemoryLog _log = new();
    private readonly SnapshotStore _photos;
    private readonly SightingKeeper _keeper;

    public SightingKeeperTests()
    {
        _photos = new SnapshotStore(_directory, 10);
        _keeper = new SightingKeeper(_photos, _log);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Somebody_leaves_a_line_and_the_very_photo_the_model_looked_at()
    {
        Assert.True(_keeper.Observe(0.87f, Start, new byte[2048]));

        Assert.Equal([(LogKind.Info, "people: somebody seen, 87% sure, photo 20261228-100000Z.jpg (2 KB)")], _log.Lines);
        Assert.Equal(2048, new FileInfo(Assert.Single(_photos.List())).Length);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.49f, false)]
    [InlineData(0.5f, true)]
    public void Below_the_level_there_is_nobody(float score, bool kept)
    {
        Assert.Equal(kept, _keeper.Observe(score, Start, [1]));
        Assert.Equal(kept ? 1 : 0, _log.Lines.Count);
    }

    [Fact]
    public void Whoever_stays_counts_again_only_after_the_cooldown()
    {
        var kept = Enumerable.Range(0, 121).Where(i => _keeper.Observe(0.9f, Start.AddSeconds(2 * i), [1]));

        Assert.Equal([0, 60, 120], kept);
    }

    [Fact]
    public void An_unsure_photo_does_not_start_the_cooldown()
    {
        _keeper.Observe(0.3f, Start, [1]);

        Assert.True(_keeper.Observe(0.9f, Start.AddSeconds(2), [1]));
    }

    [Fact]
    public void A_photo_that_cannot_be_saved_is_still_somebody_seen()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_directory)!);
        File.WriteAllText(_directory, "in the way");

        Assert.True(_keeper.Observe(0.9f, Start, [1]));

        var (kind, message) = Assert.Single(_log.Lines);
        Assert.Equal(LogKind.Error, kind);
        Assert.StartsWith("people: somebody seen, 90% sure, photo not saved: ", message);
        File.Delete(_directory);
    }
}
