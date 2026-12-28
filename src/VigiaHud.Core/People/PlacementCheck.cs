namespace VigiaHud.Core.People;

/// <summary>How a check went.</summary>
/// <param name="Looked">Photos the model looked at.</param>
/// <param name="Seen">Of those, the ones with somebody.</param>
/// <param name="Moved">Whether anything moved at all.</param>
/// <param name="Jpeg">The photo where the model was surest, upright; null if it looked at none.</param>
public sealed record PlacementResult(int Looked, int Seen, bool Moved, byte[]? Jpeg);

/// <summary>
/// The check made when the phone is put somewhere (<c>/probar</c>, DECISIONS 036): for a minute the owner walks across
/// the room, and this keeps what the watch made of it. It goes the same way as the real notices, motion first and then
/// the model, so it answers "would I be told from here?" and adjusts nothing. Thread-safe: the bot starts it and the
/// looking thread feeds it.
/// </summary>
public sealed class PlacementCheck
{
    /// <summary>Time to send the command, put the other phone away and cross.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromMinutes(1);

    private readonly object _gate = new();
    private DateTimeOffset? _from;
    private bool _pending;
    private int _looked;
    private int _seen;
    private bool _moved;
    private float _best;
    private byte[]? _jpeg;

    /// <summary>When the check under way ends; null if there is none.</summary>
    public DateTimeOffset? EndsAt
    {
        get { lock (_gate) { return _pending ? _from + Length : null; } }
    }

    /// <summary>Starts one now; one under way starts again.</summary>
    public void Start(DateTimeOffset now)
    {
        lock (_gate)
        {
            (_from, _pending, _looked, _seen, _moved, _best, _jpeg) = (now, true, 0, 0, false, 0, null);
        }
    }

    /// <summary>Whether a photo taken then belongs to the last check: whoever is in it is the owner, trying.</summary>
    public bool Covers(DateTimeOffset at)
    {
        lock (_gate)
        {
            return at >= _from && at < _from + Length;
        }
    }

    /// <param name="photo">Makes the photo, upright; only asked for if it is the best so far.</param>
    public void Observe(PersonLook look, DateTimeOffset at, Func<byte[]> photo)
    {
        ArgumentNullException.ThrowIfNull(photo);
        lock (_gate)
        {
            if (!_pending || !Covers(at))
            {
                return;
            }

            _looked++;
            _moved |= look.Reason == LookReason.Motion;
            _seen += look.Score >= SightingKeeper.Level ? 1 : 0;
            if (_jpeg is null || look.Score > _best)
            {
                (_best, _jpeg) = (look.Score, photo());
            }
        }
    }

    /// <summary>The result, once, when the time is up; null before, and when there is no check.</summary>
    public PlacementResult? TakeFinished(DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!_pending || now < _from + Length)
            {
                return null;
            }

            var result = new PlacementResult(_looked, _seen, _moved, _jpeg);
            (_pending, _jpeg) = (false, null);
            return result;
        }
    }
}
