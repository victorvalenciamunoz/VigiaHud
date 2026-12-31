using VigiaHud.Core.People;

namespace VigiaHud.Core.Tests.People;

public class PlacementCheckTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly PlacementCheck _check = new();

    [Fact]
    public void Counts_the_looks_of_its_minute_and_keeps_the_surest_photo()
    {
        _check.Start(Start);
        Look(-2, 0.9f, 1); // before it
        Look(2, 0.1f, 2);
        Look(10, 0.87f, 3);
        Look(12, 0.6f, 4);
        Look(60, 0.95f, 5); // after it

        Assert.Null(_check.TakeFinished(Start.AddSeconds(59)));
        var result = _check.TakeFinished(Start.AddSeconds(60))!;

        Assert.Equal((3, 2, true), (result.Looked, result.Seen, result.Moved));
        Assert.Equal([3], result.Jpeg!);
    }

    [Fact]
    public void The_result_is_given_once()
    {
        _check.Start(Start);

        Assert.Equal(new PlacementResult(0, 0, false, null), _check.TakeFinished(Start.AddMinutes(1)));
        Assert.Null(_check.TakeFinished(Start.AddMinutes(2)));
        Assert.Null(_check.EndsAt);
    }

    [Fact]
    public void A_review_photo_is_not_something_moving()
    {
        _check.Start(Start);
        Look(5, 0.02f, 1, LookReason.Review);

        var result = _check.TakeFinished(Start.AddMinutes(1))!;

        Assert.Equal((1, 0, false), (result.Looked, result.Seen, result.Moved));
        Assert.Equal([1], result.Jpeg!);
    }

    [Fact]
    public void Asking_again_starts_the_minute_again()
    {
        _check.Start(Start);
        Look(10, 0.9f, 1);
        _check.Start(Start.AddSeconds(30));

        Assert.Equal(Start.AddSeconds(90), _check.EndsAt);
        Assert.Null(_check.TakeFinished(Start.AddSeconds(60)));
        Assert.Equal(0, _check.TakeFinished(Start.AddSeconds(90))!.Looked);
    }

    [Fact]
    public void Without_a_check_nothing_is_kept_nor_covered()
    {
        _check.Observe(new PersonLook(0.9f, LookReason.Motion), Start, () => throw new InvalidOperationException("not to be made"));

        Assert.Null(_check.TakeFinished(Start.AddDays(1)));
        Assert.False(_check.Covers(Start));
    }

    [Fact]
    public void Its_minute_is_still_its_own_once_finished()
    {
        _check.Start(Start);
        _check.TakeFinished(Start.AddMinutes(1));

        Assert.True(_check.Covers(Start.AddSeconds(59)));
        Assert.False(_check.Covers(Start.AddSeconds(60)));
    }

    private void Look(int second, float score, byte photo, LookReason reason = LookReason.Motion) =>
        _check.Observe(new PersonLook(score, reason), Start.AddSeconds(second), () => [photo]);
}
