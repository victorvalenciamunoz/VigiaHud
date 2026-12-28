using VigiaHud.Core.Bot;
using VigiaHud.Core.Device;

namespace VigiaHud.App.Platforms.Android.Bot;

/// <summary>
/// What the bot sees of the phone: the phone's own zone, the battery from the same source as the heartbeat line, the
/// time since the watch started, when the camera last gave a frame, whether it can tell people, and a photo for <c>/foto</c> taken by the watch service.
/// </summary>
public sealed class AndroidBotEnvironment(
    IDeviceStatusSource device,
    Func<TimeSpan> watchingFor,
    Func<DateTimeOffset> lastFrameAt,
    Func<bool> seesPeople,
    Func<CancellationToken, Task<byte[]?>> takePhoto) : IBotEnvironment
{
    public TimeZoneInfo Zone => TimeZoneInfo.Local;

    public TimeSpan WatchingFor => watchingFor();

    public DateTimeOffset LastFrameAt => lastFrameAt();

    public bool SeesPeople => seesPeople();

    public DeviceStatus ReadDevice() => device.Read();

    public Task<byte[]?> TakePhotoAsync(CancellationToken cancellationToken) => takePhoto(cancellationToken);
}
