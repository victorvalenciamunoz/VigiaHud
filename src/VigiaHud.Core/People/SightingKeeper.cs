using System.Globalization;
using VigiaHud.Core.Logging;
using VigiaHud.Core.Watch;

namespace VigiaHud.Core.People;

/// <summary>Somebody seen: when, and the photo, upright.</summary>
public sealed record Sighting(DateTimeOffset At, byte[] Jpeg);

/// <summary>
/// What the watch does when the model sees somebody: a line in the log and the photo kept on the
/// phone, once per visit (DECISIONS 034). These are the moments the owner is told about if the watch is armed; disarmed,
/// the photos stay on the phone all the same. Not thread-safe: one look at a time.
/// </summary>
public sealed class SightingKeeper
{
    /// <summary>
    /// How sure the model must be. On the recordings anything from 40 to 70 % gives the same visits, and nothing without
    /// somebody goes over 15 % (DECISIONS 029).
    /// </summary>
    public const float Level = 0.5f;

    /// <summary>
    /// A visit is over after this long without seeing anybody (the owner's choice, 2026-12-28). Somebody sitting still is
    /// only looked at once a minute (<see cref="LookGate.Review"/>), so it outlasts a few looks that miss them.
    /// </summary>
    public static readonly TimeSpan VisitGap = TimeSpan.FromMinutes(5);

    private readonly SnapshotStore _photos;
    private readonly IWatchLog _log;
    private DateTimeOffset? _lastSeen;

    public SightingKeeper(SnapshotStore photos, IWatchLog log)
    {
        ArgumentNullException.ThrowIfNull(photos);
        ArgumentNullException.ThrowIfNull(log);
        _photos = photos;
        _log = log;
    }

    /// <param name="score">How sure the model is that there is somebody, 0 to 1.</param>
    /// <param name="at">When the photo was taken.</param>
    /// <param name="photo">Makes the photo the model looked at, upright; only asked for if a visit starts.</param>
    /// <returns>The start of a visit; null if there is nobody or they were already here.</returns>
    public Sighting? Observe(float score, DateTimeOffset at, Func<byte[]> photo)
    {
        ArgumentNullException.ThrowIfNull(photo);
        if (score < Level)
        {
            return null;
        }

        var sameVisit = at - _lastSeen < VisitGap;
        _lastSeen = at;
        if (sameVisit)
        {
            return null;
        }

        var jpeg = photo();
        var sure = string.Create(CultureInfo.InvariantCulture, $"people: somebody seen, {score * 100:0}% sure");
        var (path, error) = _photos.Save(at, jpeg);
        _log.Write(
            error is null ? LogKind.Info : LogKind.Error,
            error is null ? $"{sure}, photo {Path.GetFileName(path)} ({jpeg.Length / 1024} KB)" : $"{sure}, photo not saved: {error}");
        return new Sighting(at, jpeg);
    }
}
