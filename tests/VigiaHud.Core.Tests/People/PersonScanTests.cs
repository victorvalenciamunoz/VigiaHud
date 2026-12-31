using Microsoft.Extensions.Time.Testing;
using VigiaHud.Core.Logging;
using VigiaHud.Core.Motion;
using VigiaHud.Core.People;
using VigiaHud.Core.Tests.Support;
using static VigiaHud.Core.Tests.Support.SyntheticFrames;

namespace VigiaHud.Core.Tests.People;

/// <summary>The network is a fake that takes as long as the test says, moving the clock itself, so every line is exact.</summary>
public sealed class PersonScanTests : IDisposable
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
    private readonly MemoryLog _log = new();
    private readonly FakeNetwork _network;
    private readonly PersonScan _scan;
    private int _offered;

    public PersonScanTests()
    {
        _network = new FakeNetwork(_clock);
        _scan = new PersonScan(new YoloxPersonDetector(_network), _clock, _log);
    }

    public void Dispose()
    {
        _network.Go.Set();
        _scan.Dispose();
    }

    [Fact]
    public void Every_minute_a_line_says_how_many_photos_how_long_and_the_surest()
    {
        Look(tookMs: 100, sure: 0.02f);
        Look(tookMs: 300, sure: 0.81f);
        Assert.Empty(_log.Lines);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Look(tookMs: 200, sure: 0.1f);

        Assert.Equal([(LogKind.Info, "people: photos=3 quiet=0 skipped=0 failed=0 mean=200ms max=300ms surest=81%")], _log.Lines);
    }

    [Fact]
    public void Each_line_starts_from_zero()
    {
        _clock.Advance(TimeSpan.FromMinutes(1));
        Look(tookMs: 300, sure: 0.9f);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Look(tookMs: 100, sure: 0.1f);

        Assert.Equal("people: photos=1 quiet=0 skipped=0 failed=0 mean=100ms max=100ms surest=10%", _log.Lines[1].Message);
    }

    [Fact]
    public void A_photo_that_comes_during_another_is_skipped_and_the_caller_never_waits()
    {
        _network.Go.Reset();
        Assert.True(_scan.Offer(Moving, Picture));
        Assert.False(_scan.Offer(Moving, Picture));
        Assert.False(_scan.IsIdle);
        _network.Go.Set();
        WaitIdle();

        _clock.Advance(TimeSpan.FromMinutes(1));
        Look(tookMs: 0, sure: 0);

        Assert.StartsWith("people: photos=2 quiet=0 skipped=1 failed=0", _log.Lines[0].Message);
    }

    [Fact]
    public void A_fault_is_logged_once_per_line_counted_and_does_not_stop_the_next_photos()
    {
        Assert.True(_scan.IsWorking);
        Offer(() => throw new InvalidOperationException("boom"));
        Offer(() => throw new InvalidOperationException("boom"));
        Assert.False(_scan.IsWorking);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Look(tookMs: 100, sure: 0.5f);

        Assert.True(_scan.IsWorking);
        Assert.Equal(
            [
                (LogKind.Error, "people: photo failed: InvalidOperationException: boom"),
                (LogKind.Info, "people: photos=1 quiet=0 skipped=0 failed=2 mean=100ms max=100ms surest=50%"),
            ],
            _log.Lines);
    }

    [Fact]
    public void A_photo_with_nothing_moving_is_counted_but_never_made_nor_shown_to_the_model()
    {
        _network.Sure = 0.9f;
        OfferStill(Picture); // the first one is always looked at
        OfferStill(() => throw new InvalidOperationException("not to be made"));
        _clock.Advance(TimeSpan.FromSeconds(59));
        OfferStill(() => throw new InvalidOperationException("not to be made"));
        _clock.Advance(TimeSpan.FromSeconds(1));
        OfferStill(Picture); // a minute without a look

        Assert.Equal([(LogKind.Info, "people: photos=2 quiet=2 skipped=0 failed=0 mean=0ms max=0ms surest=90%")], _log.Lines);
    }

    [Fact]
    public void The_line_comes_even_if_the_model_does_not_look()
    {
        OfferStill(Picture);
        _clock.Advance(TimeSpan.FromSeconds(30));
        Look(tookMs: 0, sure: 0.2f);
        Look(tookMs: 0, sure: 0.2f);
        OfferStill(Picture);
        _clock.Advance(TimeSpan.FromSeconds(30));
        OfferStill(() => throw new InvalidOperationException("not to be made"));

        Assert.StartsWith("people: photos=4 quiet=1 skipped=0 failed=0", Assert.Single(_log.Lines).Message);
    }

    [Fact]
    public void Whoever_offers_a_photo_is_told_how_sure_the_model_is_but_only_if_it_looked()
    {
        var told = new List<PersonLook>();
        _network.Sure = 0.75f;
        foreach (var _ in Enumerable.Range(0, 2))
        {
            Assert.True(_scan.Offer(() => Wall(seed: 1), Picture, told.Add)); // the second one has nothing moving
            WaitIdle();
        }

        Assert.Equal([new PersonLook(0.75f, LookReason.Review)], told);
    }

    [Fact]
    public void A_fault_in_what_is_done_about_it_does_not_stop_the_next_photos()
    {
        Assert.True(_scan.Offer(Moving, Picture, _ => throw new InvalidOperationException("boom")));
        WaitIdle();
        _clock.Advance(TimeSpan.FromMinutes(1));
        Look(tookMs: 100, sure: 0.5f);

        Assert.Equal(
            [
                (LogKind.Error, "people: photo failed: InvalidOperationException: boom"),
                (LogKind.Info, "people: photos=1 quiet=0 skipped=0 failed=1 mean=100ms max=100ms surest=50%"),
            ],
            _log.Lines);
    }

    [Fact]
    public void Once_stopped_it_takes_no_more_photos()
    {
        _scan.Dispose();

        Assert.False(_scan.Offer(Moving, Picture));
        Assert.True(_scan.IsIdle);
    }

    private void Look(int tookMs, float sure)
    {
        (_network.Takes, _network.Sure) = (TimeSpan.FromMilliseconds(tookMs), sure);
        Offer(Picture);
    }

    private void OfferStill(Func<RgbImage> picture)
    {
        Assert.True(_scan.Offer(() => Wall(seed: 1), picture));
        WaitIdle();
    }

    private void Offer(Func<RgbImage> picture)
    {
        Assert.True(_scan.Offer(Moving, picture));
        WaitIdle();
    }

    /// <summary>A photo unlike the one before: a square that jumps from side to side.</summary>
    private LumaImage Moving() => Wall(seed: 1, square: (_offered++ % 2 == 0 ? 20 : 80, 40));

    private void WaitIdle() => Assert.True(SpinWait.SpinUntil(() => _scan.IsIdle, TimeSpan.FromSeconds(5)));

    private static RgbImage Picture() => new(32, 32, new byte[32 * 32 * 3]);

    private sealed class FakeNetwork(FakeTimeProvider clock) : INeuralNetwork
    {
        public ManualResetEventSlim Go { get; } = new(true);

        public TimeSpan Takes { get; set; }

        public float Sure { get; set; }

        public int InputWidth => 32;

        public int InputHeight => 32;

        public float[] Run(float[] input)
        {
            Go.Wait();
            clock.Advance(Takes);
            // 16 + 4 + 1 candidates; the first one is the person.
            var output = new float[21 * YoloxPersonDetector.ValuesPerCandidate];
            (output[YoloxPersonDetector.Objectness], output[YoloxPersonDetector.Person]) = (1, Sure);
            return output;
        }
    }
}
