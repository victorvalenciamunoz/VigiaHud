using System.Globalization;
using VigiaHud.Core.Logging;
using VigiaHud.Core.Motion;

namespace VigiaHud.Core.People;

/// <summary>What came of a look: how sure the model is that there is somebody, 0 to 1, and why it looked.</summary>
public readonly record struct PersonLook(float Score, LookReason Reason);

/// <summary>
/// Passes the watch's photos through the person model, one at a time and away from the camera's thread: those with
/// motion and one a minute in any case (<see cref="LookGate"/>). It leaves a line in the log every so often: how many
/// photos were looked at, how many had nothing moving, how long each look took and the surest one. What the watch does
/// about it is up to whoever offers the photo. It can never hold the watch back: a photo that comes while another is being looked
/// at is skipped, and a fault is counted and logged.
/// </summary>
public sealed class PersonScan : IDisposable
{
    public static readonly TimeSpan DefaultReportInterval = TimeSpan.FromMinutes(1);

    /// <summary>More than any photo should take; past it, the look is stuck and is left behind.</summary>
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private readonly YoloxPersonDetector _detector;
    private readonly TimeProvider _clock;
    private readonly IWatchLog _log;
    private readonly TimeSpan _reportInterval;

    /// <summary>Only used by the look under way, and there is one at a time.</summary>
    private readonly LookGate _wake = new();

    private readonly object _gate = new();
    private Task _look = Task.CompletedTask;
    private bool _stopped;

    private DateTimeOffset _reportFrom;
    private int _photos;
    private int _quiet;
    private int _skipped;
    private int _failed;
    private TimeSpan _total;
    private TimeSpan _longest;
    private float _surest;

    public PersonScan(YoloxPersonDetector detector, TimeProvider clock, IWatchLog log, TimeSpan? reportInterval = null)
    {
        ArgumentNullException.ThrowIfNull(detector);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(log);
        _detector = detector;
        _clock = clock;
        _log = log;
        _reportInterval = reportInterval ?? DefaultReportInterval;
        _reportFrom = clock.GetUtcNow();
    }

    /// <summary>Whether the last look is over; false means it is stuck and what it uses must not be freed.</summary>
    public bool IsIdle
    {
        get { lock (_gate) { return _look.IsCompleted; } }
    }

    /// <summary>Whether the last photo went well: false means the watch cannot tell people now.</summary>
    public bool IsWorking { get; private set; } = true;

    /// <summary>A photo to look at, if nothing else is being looked at. Returns at once.</summary>
    /// <param name="grey">Makes the small grey picture the motion is told from; called on the looking thread.</param>
    /// <param name="picture">Makes the picture, upright; called on the looking thread too, and only if the model is to look.</param>
    /// <param name="looked">Told what came of it, also on the looking thread; not if it did not look.</param>
    /// <returns>Whether it was taken; what comes during another look is not.</returns>
    public bool Offer(Func<LumaImage> grey, Func<RgbImage> picture, Action<PersonLook>? looked = null)
    {
        ArgumentNullException.ThrowIfNull(grey);
        ArgumentNullException.ThrowIfNull(picture);
        lock (_gate)
        {
            if (_stopped)
            {
                return false;
            }

            if (!_look.IsCompleted)
            {
                _skipped++;
                return false;
            }

            _look = Task.Run(() => Look(grey, picture, looked));
            return true;
        }
    }

    /// <summary>Takes no more photos and waits for the one being looked at.</summary>
    public void Dispose()
    {
        Task look;
        lock (_gate)
        {
            _stopped = true;
            look = _look;
        }

        look.Wait(StopWait);
    }

    private void Look(Func<LumaImage> grey, Func<RgbImage> picture, Action<PersonLook>? looked)
    {
        var took = TimeSpan.Zero;
        float? score = null;
        string? fault = null;
        try
        {
            var reason = _wake.Observe(grey(), _clock.GetUtcNow());
            if (reason != LookReason.None)
            {
                var started = _clock.GetTimestamp();
                var sure = _detector.Score(picture());
                took = _clock.GetElapsedTime(started);
                looked?.Invoke(new PersonLook(sure, reason));
                score = sure;
            }
        }
        catch (Exception error)
        {
            fault = $"{error.GetType().Name}: {error.Message}";
        }

        string? report = null;
        lock (_gate)
        {
            IsWorking = fault is null;
            if (score is { } seen)
            {
                _photos++;
                _total += took;
                _longest = took > _longest ? took : _longest;
                _surest = Math.Max(_surest, seen);
            }
            else if (fault is null)
            {
                _quiet++;
            }
            else if (_failed++ > 0)
            {
                // Once per report is enough to know why; the count says how often.
                fault = null;
            }

            var now = _clock.GetUtcNow();
            if (now - _reportFrom >= _reportInterval)
            {
                report = Report();
                _reportFrom = now;
                (_photos, _quiet, _skipped, _failed, _total, _longest, _surest) = (0, 0, 0, 0, TimeSpan.Zero, TimeSpan.Zero, 0);
            }
        }

        if (fault is not null)
        {
            _log.Write(LogKind.Error, $"people: photo failed: {fault}");
        }

        if (report is not null)
        {
            _log.Write(LogKind.Info, report);
        }
    }

    private string Report() => string.Create(CultureInfo.InvariantCulture,
        $"people: photos={_photos} quiet={_quiet} skipped={_skipped} failed={_failed} mean={(_photos > 0 ? _total.TotalMilliseconds / _photos : 0):0}ms max={_longest.TotalMilliseconds:0}ms surest={_surest * 100:0}%");
}
