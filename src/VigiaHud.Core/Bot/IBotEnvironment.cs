using VigiaHud.Core.Device;

namespace VigiaHud.Core.Bot;

/// <summary>What the bot needs from the phone, given by the app (step 5) and faked in tests.</summary>
public interface IBotEnvironment
{
    /// <summary>The phone's zone, for every time the owner reads.</summary>
    TimeZoneInfo Zone { get; }

    /// <summary>How long the watch has been running.</summary>
    TimeSpan WatchingFor { get; }

    /// <summary>When the camera last gave a frame; when the watch started, if it has given none yet.</summary>
    DateTimeOffset LastFrameAt { get; }

    /// <summary>Whether the watch can tell people now: false without the person model or while it fails.</summary>
    bool SeesPeople { get; }

    DeviceStatus ReadDevice();

    /// <summary>A JPEG of the room now, from the camera stream; null if the camera is not ready.</summary>
    Task<byte[]?> TakePhotoAsync(CancellationToken cancellationToken);
}

/// <summary>The little the bot must remember across restarts; kept by the app in the phone's preferences.</summary>
public interface IBotMemory
{
    /// <summary>When the last daily heartbeat was written (it may have gone out later, from the outbox).</summary>
    DateTimeOffset? LastDailyHeartbeat { get; set; }

    /// <summary>When the bot first ran and began to wait for its first daily heartbeat (DECISIONS 040); null before that.</summary>
    DateTimeOffset? HeartbeatsSince { get; set; }

    /// <summary>Whether the owner is told about whoever is seen; true until they say otherwise (DECISIONS 035).</summary>
    bool Armed { get; set; }
}
