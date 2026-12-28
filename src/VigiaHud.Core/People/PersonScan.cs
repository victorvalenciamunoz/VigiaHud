using System.Globalization;
using VigiaHud.Core.Logging;

namespace VigiaHud.Core.People;

/// <summary>
/// Passes the watch's photos through the person model, one at a time and away from the camera's thread, and leaves a
/// line in the log every so often: how many photos, how long each took and the surest one. Only numbers for now: what
/// the watch does about it is step 6. It can never hold the watch back: a photo that comes while another is being looked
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
    private readonly object _gate = new();
    private Task _look = Task.CompletedTask;
    private bool _stopped;

    private DateTimeOffset _reportFrom;
    private int _photos;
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

    /// <summary>A photo to look at, if nothing else is being looked at. Returns at once.</summary>
    /// <param name="picture">Makes the picture, upright; called on the looking thread, so it may take its time.</param>
    /// <returns>Whether it will be looked at.</returns>
    public bool Offer(Func<RgbImage> picture)
    {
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

            _look = Task.Run(() => Look(picture));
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

    private void Look(Func<RgbImage> picture)
    {
        var started = _clock.GetTimestamp();
        float? score = null;
        string? fault = null;
        try
        {
            score = _detector.Score(picture());
        }
        catch (Exception error)
        {
            fault = $"{error.GetType().Name}: {error.Message}";
        }

        var took = _clock.GetElapsedTime(started);
        string? report = null;
        lock (_gate)
        {
            if (score is { } sure)
            {
                _photos++;
                _total += took;
                _longest = took > _longest ? took : _longest;
                _surest = Math.Max(_surest, sure);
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
                (_photos, _skipped, _failed, _total, _longest, _surest) = (0, 0, 0, TimeSpan.Zero, TimeSpan.Zero, 0);
            }
        }

        if (fault is not null)
        {
            _log.Write(LogKind.Error, $"people: photo not looked at: {fault}");
        }

        if (report is not null)
        {
            _log.Write(LogKind.Info, report);
        }
    }

    private string Report() => string.Create(CultureInfo.InvariantCulture,
        $"people: photos={_photos} skipped={_skipped} failed={_failed} mean={(_photos > 0 ? _total.TotalMilliseconds / _photos : 0):0}ms max={_longest.TotalMilliseconds:0}ms surest={_surest * 100:0}%");
}
