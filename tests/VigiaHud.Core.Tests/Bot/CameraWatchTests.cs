using VigiaHud.Core.Bot;

namespace VigiaHud.Core.Tests.Bot;

public class CameraWatchTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 27, 2, 0, 0, TimeSpan.Zero);

    private readonly CameraWatch _watch = new();

    [Fact]
    public void A_camera_giving_frames_says_nothing()
    {
        for (var minute = 0; minute < 30; minute++)
        {
            Assert.Null(_watch.Observe(T0.AddMinutes(minute).AddSeconds(-2), T0.AddMinutes(minute)));
        }
    }

    [Fact]
    public void Five_minutes_without_frames_are_told_once_since_the_last_one()
    {
        for (var minute = 0; minute < 5; minute++)
        {
            Assert.Null(_watch.Observe(T0, T0.AddMinutes(minute)));
        }

        Assert.Equal(new CameraNotice.Lost(T0), _watch.Observe(T0, T0.AddMinutes(5)));
        Assert.Null(_watch.Observe(T0, T0.AddMinutes(6)));
        Assert.Null(_watch.Observe(T0, T0.AddHours(6)));
    }

    [Fact]
    public void A_shorter_silence_says_nothing_either_way()
    {
        Assert.Null(_watch.Observe(T0, T0.AddMinutes(4)));
        Assert.Null(_watch.Observe(T0.AddMinutes(5), T0.AddMinutes(5)));
    }

    [Fact]
    public void Its_return_is_told_once_with_the_length_of_the_silence()
    {
        _watch.Observe(T0, T0.AddMinutes(5));

        Assert.Equal(new CameraNotice.Back(TimeSpan.FromMinutes(42)), _watch.Observe(T0.AddMinutes(42), T0.AddMinutes(42).AddSeconds(1)));
        Assert.Null(_watch.Observe(T0.AddMinutes(43), T0.AddMinutes(43)));
    }

    [Fact]
    public void A_stray_frame_already_old_is_not_a_return()
    {
        _watch.Observe(T0, T0.AddMinutes(5));

        // One frame at minute 6, and the phone slept until minute 20.
        Assert.Null(_watch.Observe(T0.AddMinutes(6), T0.AddMinutes(20)));
        Assert.Equal(new CameraNotice.Back(TimeSpan.FromMinutes(30)), _watch.Observe(T0.AddMinutes(30), T0.AddMinutes(30)));
    }

    [Fact]
    public void A_second_silence_is_told_again()
    {
        _watch.Observe(T0, T0.AddMinutes(5));
        _watch.Observe(T0.AddMinutes(10), T0.AddMinutes(10));

        Assert.Equal(new CameraNotice.Lost(T0.AddMinutes(10)), _watch.Observe(T0.AddMinutes(10), T0.AddMinutes(15)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(3600, true)]
    public void It_is_blind_after_a_minute(int seconds, bool blind) =>
        Assert.Equal(blind ? T0 : null, CameraWatch.BlindSince(T0, T0.AddSeconds(seconds)));
}
