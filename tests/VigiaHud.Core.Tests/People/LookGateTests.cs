using VigiaHud.Core.Motion;
using VigiaHud.Core.People;
using static VigiaHud.Core.Tests.Support.SyntheticFrames;

namespace VigiaHud.Core.Tests.People;

/// <summary>Made-up 160x120 grey photos, one every 2 s as the watch gives them.</summary>
public class LookGateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly LookGate _gate = new();
    private int _seconds = -2;

    [Fact]
    public void The_first_photo_is_looked_at() => Assert.Equal(LookReason.Review, See(Wall(seed: 1)));

    [Fact]
    public void In_an_empty_room_only_one_photo_a_minute_is_looked_at()
    {
        var reasons = Enumerable.Range(0, 61).Select(i => See(Wall(seed: i))).ToList();

        Assert.Equal([0, 30, 60], reasons.Index().Where(r => r.Item == LookReason.Review).Select(r => r.Index));
        Assert.DoesNotContain(LookReason.Motion, reasons);
    }

    [Fact]
    public void Somebody_appearing_is_looked_at_in_that_same_photo_and_in_the_one_where_they_are_gone()
    {
        See(Wall(seed: 1));

        Assert.Equal(LookReason.Motion, See(Wall(seed: 2, square: (20, 40))));
        Assert.Equal(LookReason.Motion, See(Wall(seed: 3)));
        Assert.Equal(LookReason.None, See(Wall(seed: 4)));
    }

    [Fact]
    public void The_light_changing_all_over_is_looked_at_too()
    {
        See(Wall(seed: 1));
        Assert.Equal(MotionVerdict.LightChange, Verdict(Wall(seed: 1), Scrambled()));

        Assert.Equal(LookReason.Motion, See(Scrambled()));
    }

    [Fact]
    public void The_minute_counts_from_the_last_look_whatever_woke_it()
    {
        See(Wall(seed: 1));
        for (var i = 0; i < 9; i++)
        {
            Assert.Equal(LookReason.None, See(Wall(seed: 1)));
        }

        Assert.Equal(LookReason.Motion, See(Wall(seed: 1, square: (20, 40)))); // second 20
        for (var i = 0; i < 29; i++)
        {
            Assert.Equal(LookReason.None, See(Wall(seed: 1, square: (20, 40))));
        }

        Assert.Equal(LookReason.Review, See(Wall(seed: 1, square: (20, 40)))); // second 80
    }

    private LookReason See(LumaImage photo) => _gate.Observe(photo, Start.AddSeconds(_seconds += 2));

    private static MotionVerdict Verdict(LumaImage before, LumaImage after)
    {
        var detector = new MotionDetector(LookGate.Sensitive);
        detector.Observe(before);
        return detector.Observe(after).Verdict;
    }
}
