namespace VigiaHud.Core.Bot;

/// <summary>Something about the camera the owner should hear (DECISIONS 030).</summary>
public abstract record CameraNotice
{
    private CameraNotice()
    {
    }

    /// <summary>No frame for <see cref="CameraWatch.NoticeAfter"/>: the watch is alive but sees nothing.</summary>
    public sealed record Lost(DateTimeOffset Since) : CameraNotice;

    /// <summary>Frames again after a silence the owner was told about.</summary>
    public sealed record Back(TimeSpan Silence) : CameraNotice;
}

/// <summary>
/// Tells, from regular looks at when the camera last gave a frame, when the owner should hear that it went silent and
/// that it came back, once each. It looks at the frames themselves and not at what the camera says of itself, so any
/// cause counts: taken by another app, stalled, never opened. No clock of its own: the time comes with each look.
/// </summary>
public sealed class CameraWatch
{
    public static readonly TimeSpan NoticeAfter = TimeSpan.FromMinutes(5);

    /// <summary>
    /// From here on the heartbeat and <c>/estado</c> say there are no frames. Shorter than the notice, because the
    /// owner is reading it now; longer than the second or two a normal reopening takes.
    /// </summary>
    public static readonly TimeSpan BlindAfter = TimeSpan.FromMinutes(1);

    private DateTimeOffset? _toldSince;

    /// <summary>Since when there are no frames, or null if the camera is giving them.</summary>
    public static DateTimeOffset? BlindSince(DateTimeOffset lastFrameAt, DateTimeOffset now) =>
        now - lastFrameAt >= BlindAfter ? lastFrameAt : null;

    /// <summary>A look at <paramref name="now"/>; returns what to tell, usually nothing.</summary>
    /// <param name="lastFrameAt">When the last frame came, or when the watch started if none has.</param>
    public CameraNotice? Observe(DateTimeOffset lastFrameAt, DateTimeOffset now)
    {
        var silent = now - lastFrameAt >= NoticeAfter;
        if (silent && _toldSince is null)
        {
            _toldSince = lastFrameAt;
            return new CameraNotice.Lost(lastFrameAt);
        }

        if (!silent && _toldSince is { } since)
        {
            _toldSince = null;
            return new CameraNotice.Back(lastFrameAt - since);
        }

        return null;
    }
}
