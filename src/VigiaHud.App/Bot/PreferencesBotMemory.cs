using System.Globalization;
using VigiaHud.Core.Bot;

namespace VigiaHud.App.Bot;

/// <summary>What the bot must remember across restarts, in the app's preferences (DECISIONS 019 and 040): the last heartbeat, since when it waits for the first one, and whether it is armed.</summary>
public sealed class PreferencesBotMemory : IBotMemory
{
    private const string LastHeartbeatKey = "bot_last_heartbeat";
    private const string HeartbeatsSinceKey = "bot_heartbeats_since";
    private const string ArmedKey = "bot_armed";

    public bool Armed
    {
        get => Preferences.Default.Get(ArmedKey, true);
        set => Preferences.Default.Set(ArmedKey, value);
    }

    public DateTimeOffset? LastDailyHeartbeat
    {
        get => ReadInstant(LastHeartbeatKey);
        set => WriteInstant(LastHeartbeatKey, value);
    }

    public DateTimeOffset? HeartbeatsSince
    {
        get => ReadInstant(HeartbeatsSinceKey);
        set => WriteInstant(HeartbeatsSinceKey, value);
    }

    private static DateTimeOffset? ReadInstant(string key) =>
        DateTimeOffset.TryParse(Preferences.Default.Get(key, string.Empty), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? value
            : null;

    private static void WriteInstant(string key, DateTimeOffset? value)
    {
        if (value is { } instant)
        {
            Preferences.Default.Set(key, instant.ToString("O", CultureInfo.InvariantCulture));
        }
        else
        {
            Preferences.Default.Remove(key);
        }
    }
}
