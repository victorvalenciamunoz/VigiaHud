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
        var jpeg = new byte[2048];

        Assert.Equal(new Sighting(Start, jpeg), _keeper.Observe(0.87f, Start, () => jpeg));

        Assert.Equal([(LogKind.Info, "people: somebody seen, 87% sure, photo 20261228-100000Z.jpg (2 KB)")], _log.Lines);
        Assert.Equal(2048, new FileInfo(Assert.Single(_photos.List())).Length);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.49f, false)]
    [InlineData(0.5f, true)]
    public void Below_the_level_there_is_nobody(float score, bool kept)
    {
        Assert.Equal(kept, _keeper.Observe(score, Start, Photo) is not null);
        Assert.Equal(kept ? 1 : 0, _log.Lines.Count);
    }

    [Fact]
    public void Whoever_stays_an_hour_is_one_visit_even_if_seen_only_now_and_then()
    {
        var kept = Enumerable.Range(0, 60).Where(minute => _keeper.Observe(minute % 4 == 0 ? 0.9f : 0.1f, Start.AddMinutes(minute), Photo) is not null);

        Assert.Equal([0], kept);
    }

    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public void A_visit_is_over_five_minutes_after_the_last_time_somebody_was_seen(int secondsLater, bool another)
    {
        _keeper.Observe(0.9f, Start, Photo);
        var lastSeen = Start.AddMinutes(3);
        _keeper.Observe(0.9f, lastSeen, () => throw new InvalidOperationException("not to be made"));

        Assert.Equal(another, _keeper.Observe(0.9f, lastSeen.AddSeconds(secondsLater), Photo) is not null);
    }

    [Fact]
    public void An_unsure_photo_does_not_start_a_visit()
    {
        _keeper.Observe(0.3f, Start, Photo);

        Assert.NotNull(_keeper.Observe(0.9f, Start.AddSeconds(2), Photo));
    }

    [Fact]
    public void A_photo_that_cannot_be_saved_is_still_somebody_seen()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_directory)!);
        File.WriteAllText(_directory, "in the way");

        Assert.NotNull(_keeper.Observe(0.9f, Start, Photo));

        var (kind, message) = Assert.Single(_log.Lines);
        Assert.Equal(LogKind.Error, kind);
        Assert.StartsWith("people: somebody seen, 90% sure, photo not saved: ", message);
        File.Delete(_directory);
    }

    private static byte[] Photo() => [1];
}
