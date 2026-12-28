using VigiaHud.Core.Motion;

namespace VigiaHud.Core.People;

/// <summary>Why the person model looks at a photo, or that it does not.</summary>
public enum LookReason
{
    /// <summary>Nothing moves and the last look is recent: the photo is let go.</summary>
    None,

    /// <summary>Something changed since the photo before, the light included: whoever comes in may switch it on.</summary>
    Motion,

    /// <summary>No look for <see cref="LookGate.Review"/>: one is due although nothing moves.</summary>
    Review,
}

/// <summary>
/// Decides which photos of the watch the person model looks at (DECISIONS 033): those with motion, and one every
/// <see cref="Review"/> in any case, so that a motion detector that sees nothing never leaves the watch blind. The same
/// class runs on the phone and in the console. Not thread-safe: one per stream of photos.
/// </summary>
public sealed class LookGate
{
    /// <summary>
    /// The same everywhere, and sensitive: a look too many costs a bit of battery, a look too few may miss somebody.
    /// One photo is enough, as the watch only has one every 2 s.
    /// </summary>
    public static readonly MotionSettings Sensitive = new() { Threshold = 10, MinArea = 0.005, Consecutive = 1 };

    /// <summary>The longest without a look (the owner's choice, 2026-12-28).</summary>
    public static readonly TimeSpan Review = TimeSpan.FromMinutes(1);

    private readonly MotionDetector _motion = new(Sensitive);
    private DateTimeOffset? _lastLook;

    /// <param name="frame">The photo in grey, the size the recordings keep (160x120).</param>
    /// <param name="at">When it was taken.</param>
    public LookReason Observe(LumaImage frame, DateTimeOffset at)
    {
        var verdict = _motion.Observe(frame).Verdict;
        var reason = verdict is MotionVerdict.Motion or MotionVerdict.LightChange ? LookReason.Motion
            : _lastLook is { } last && at - last < Review ? LookReason.None
            : LookReason.Review;
        if (reason != LookReason.None)
        {
            _lastLook = at;
        }

        return reason;
    }
}
