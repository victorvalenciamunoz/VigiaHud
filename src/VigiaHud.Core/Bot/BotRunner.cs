using VigiaHud.Core.Logging;
using VigiaHud.Core.People;
using VigiaHud.Core.Recording;
using VigiaHud.Core.Telegram;

namespace VigiaHud.Core.Bot;

/// <summary>
/// The whole bot, so the app only has to start it (CLAUDE.md: the app orchestrates, Core decides). Two loops: the
/// poller, which answers the owner's commands and reports outages, and the clock, which writes the daily heartbeat
/// and sends whatever waits in the outbox. Answers to commands go straight out (a failed answer makes the command
/// come again); everything the bot says on its own goes through the <see cref="Outbox"/>.
/// </summary>
public sealed class BotRunner
{
    public static readonly TimeOnly DefaultHeartbeatAt = new(9, 0);

    /// <summary>Outages shorter than this are not reported to the owner, only logged and counted daily (DECISIONS 019).</summary>
    public static readonly TimeSpan MinOutageToNotify = TimeSpan.FromMinutes(5);

    /// <summary>
    /// An order older than this when it arrives may no longer be what the owner wants (DECISIONS 038). Above the longest
    /// wait between polls, so that a short cut does not cost one.
    /// </summary>
    public static readonly TimeSpan LateAfter = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The clock loop never sleeps longer than this and asks the wall clock again on waking: a timer may not count
    /// while the CPU sleeps, the wall clock always does.
    /// </summary>
    private static readonly TimeSpan MaxNap = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private readonly ITelegramClient _client;
    private readonly long _owner;
    private readonly IBotEnvironment _environment;
    private readonly IBotMemory _memory;
    private readonly TimeProvider _clock;
    private readonly IWatchLog _log;
    private readonly BotBrain _brain;
    private readonly TelegramPoller _poller;
    private readonly DailyHeartbeatSchedule _schedule;
    private readonly List<Outage> _outages = [];
    private readonly PowerWatch _power = new();
    private readonly CameraWatch _camera = new();
    private readonly Recorder? _recorder;
    private readonly PlacementCheck? _check;

    /// <param name="recorder">Test recordings for <c>/grabar</c>; without one the bot says it cannot record.</param>
    /// <param name="check">The check for <c>/probar</c>, fed by the watch; without one the bot says it cannot.</param>
    public BotRunner(
        ITelegramClient client,
        long ownerChatId,
        IBotEnvironment environment,
        IBotMemory memory,
        TimeProvider clock,
        IWatchLog log,
        TimeOnly? heartbeatAt = null,
        TimeSpan? pollWait = null,
        Recorder? recorder = null,
        PlacementCheck? check = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(log);
        _client = client;
        _owner = ownerChatId;
        _environment = environment;
        _memory = memory;
        _clock = clock;
        _log = log;
        _recorder = recorder;
        _check = check;
        _brain = new BotBrain(ownerChatId);
        _poller = new TelegramPoller(client, clock, log, pollWait);
        _schedule = new DailyHeartbeatSchedule(heartbeatAt ?? DefaultHeartbeatAt, environment.Zone);
        Outbox = new Outbox(client, ownerChatId, clock, log, environment.Zone);
    }

    /// <summary>Where the bot's own messages wait for the network: heartbeat, outage, camera, power and battery notices.</summary>
    public Outbox Outbox { get; }

    /// <summary>The phone says the network is back: if the bot was waiting to retry, it retries now (DECISIONS 023).</summary>
    /// <returns>Whether a wait was cut.</returns>
    public bool NetworkAvailable() => _poller.RetryNow();

    /// <summary>
    /// Somebody has been seen: if armed, the photo goes to the owner now, or waits in the outbox for the network. From any
    /// thread; never throws but for the caller's cancellation.
    /// </summary>
    public async Task TellAsync(Sighting sighting, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sighting);
        if (_check?.Covers(sighting.At) == true)
        {
            _log.Write(LogKind.Info, "people: seen during /probar; its answer tells the owner");
            return;
        }

        if (!_memory.Armed)
        {
            _log.Write(LogKind.Info, "people: disarmed; owner not told");
            return;
        }

        Outbox.Enqueue(BotTexts.SomebodySeen(sighting.At, _environment.Zone), sighting.Jpeg);
        _log.Write(LogKind.Info, await Outbox.FlushAsync(cancellationToken).ConfigureAwait(false) > 0 && Outbox.Count == 0
            ? "people: owner told"
            : "people: notice waiting for the network");
    }

    /// <summary>Runs both loops until cancelled; never ends on its own.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _log.Write(LogKind.Info, "telegram: bot started");
        await Task.WhenAll(
            _poller.RunAsync(HandleAsync, ReconnectedAsync, GaveUpAsync, cancellationToken),
            ClockAsync(cancellationToken)).ConfigureAwait(false);
    }

    private async Task HandleAsync(IncomingMessage message, CancellationToken cancellationToken)
    {
        var decision = _brain.Decide(message);
        var received = _clock.GetUtcNow();
        if (received - message.SentAt > LateAfter && IsRiskyLate(decision))
        {
            // Never silently: the owner may be counting on it.
            await _client.SendMessageAsync(_owner, BotTexts.TooLate(Asked(decision), decision is BotDecision.SetArmed, message.SentAt, received, _environment.Zone), cancellationToken).ConfigureAwait(false);
            _log.Write(LogKind.Info, $"telegram: {Asked(decision)} came {(received - message.SentAt).TotalMinutes:0} min late; not obeyed");
            await Outbox.FlushAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        switch (decision)
        {
            case BotDecision.Ignore ignore:
                if (ignore.LogLine is { } line)
                {
                    _log.Write(LogKind.Info, line);
                }

                return;

            case BotDecision.Reply reply:
                await _client.SendMessageAsync(_owner, reply.Text, cancellationToken).ConfigureAwait(false);
                break;

            case BotDecision.SendStatus:
                var asked = _clock.GetUtcNow();
                var status = BotTexts.Status(_environment.ReadDevice(), _environment.WatchingFor, CameraWatch.BlindSince(_environment.LastFrameAt, asked), _memory.Armed, _environment.SeesPeople, _memory.LastDailyHeartbeat, asked, _environment.Zone);
                await _client.SendMessageAsync(_owner, status, cancellationToken).ConfigureAwait(false);
                break;

            case BotDecision.SendPhoto:
                var jpeg = await _environment.TakePhotoAsync(cancellationToken).ConfigureAwait(false);
                if (jpeg is null)
                {
                    await _client.SendMessageAsync(_owner, BotTexts.CameraNotReady, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    var caption = BotTexts.PhotoCaption(_clock.GetUtcNow(), _environment.Zone);
                    await _client.SendPhotoAsync(_owner, jpeg, caption, cancellationToken).ConfigureAwait(false);
                }

                break;

            case BotDecision.SetArmed set:
                // Before answering: if the answer cannot go out, the owner's wish still stands.
                _memory.Armed = set.Armed;
                await _client.SendMessageAsync(_owner, set.Armed ? BotTexts.ArmedNow(_environment.SeesPeople) : BotTexts.DisarmedNow, cancellationToken).ConfigureAwait(false);
                break;

            case BotDecision.StartCheck:
                var canCheck = _check is not null && _environment.SeesPeople;
                if (canCheck)
                {
                    _check!.Start(_clock.GetUtcNow());
                }

                await _client.SendMessageAsync(_owner, BotTexts.CheckStarted(canCheck), cancellationToken).ConfigureAwait(false);
                break;

            case BotDecision.Record record:
                await _client.SendMessageAsync(_owner, Record(record.Command), cancellationToken).ConfigureAwait(false);
                break;
        }

        // Proof for the judge that the owner was answered; never the owner's own words, only what was asked.
        _log.Write(LogKind.Info, $"telegram: answered {Asked(decision)}");

        // The owner just reached us: Telegram works, a good moment for what was waiting.
        await Outbox.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The orders that could leave the owner without notices, or act out a scene with nobody there, if obeyed hours later.
    /// Arming is not one: a notice too many beats a silence (DECISIONS 035). Nor is one already obeyed, whose answer is
    /// what is late.
    /// </summary>
    private bool IsRiskyLate(BotDecision decision) => decision switch
    {
        BotDecision.SetArmed { Armed: false } => _memory.Armed,
        BotDecision.StartCheck => true,
        BotDecision.Record { Command: RecordingCommand.Start } => _recorder is { Current: null },
        _ => false,
    };

    /// <summary>An answer that would not go out: the owner hears it instead of waiting for it (DECISIONS 031).</summary>
    private async Task GaveUpAsync(IncomingMessage message, CancellationToken cancellationToken)
    {
        var decision = _brain.Decide(message);
        if (decision is BotDecision.Ignore)
        {
            return;
        }

        var asked = Asked(decision) is ['/', ..] command ? command : null;
        Outbox.Enqueue(BotTexts.NotAnswered(asked, message.SentAt, _clock.GetUtcNow(), _environment.Zone));
        await Outbox.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string Asked(BotDecision decision) => decision switch
    {
        BotDecision.SendStatus => "/estado",
        BotDecision.SendPhoto => "/foto",
        BotDecision.SetArmed { Armed: true } => "/armar",
        BotDecision.SetArmed => "/desarmar",
        BotDecision.StartCheck => "/probar",
        BotDecision.Reply { Text: BotTexts.Help } => "/ayuda",
        BotDecision.Record { Command: RecordingCommand.Stop } => "/grabar parar",
        BotDecision.Record => "/grabar",
        _ => "other text",
    };

    /// <summary>Carries out a <c>/grabar</c> and says how it went.</summary>
    private string Record(RecordingCommand command)
    {
        switch (command)
        {
            case RecordingCommand.Usage:
                return BotTexts.RecordingUsage;
            case RecordingCommand.Invalid invalid:
                return BotTexts.RecordingProblem(invalid.Problem);
        }

        if (_recorder is null)
        {
            return BotTexts.RecordingUnavailable;
        }

        if (command is RecordingCommand.Stop)
        {
            return _recorder.Stop() is { } stopped ? BotTexts.RecordingFinished(stopped) : BotTexts.NotRecording;
        }

        var start = (RecordingCommand.Start)command;
        return _recorder.Start(start.Duration, start.Name) switch
        {
            RecordingStart.Started started => BotTexts.RecordingStarted(started.Recording),
            RecordingStart.Busy busy => BotTexts.RecordingBusy(busy.Recording, _clock.GetUtcNow()),
            RecordingStart.NoSpace noSpace => BotTexts.RecordingNoSpace(noSpace.FreeBytes),
            _ => throw new InvalidOperationException($"Unknown start {start.GetType().Name}"),
        };
    }

    private async Task ReconnectedAsync(Outage outage, CancellationToken cancellationToken)
    {
        lock (_outages)
        {
            _outages.Add(outage);
        }

        if (IsWorthNotifying(outage))
        {
            Outbox.Enqueue(BotTexts.Reconnected(outage, _environment.Zone));
        }

        await Outbox.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Only outages of <see cref="MinOutageToNotify"/> or more get a message; Wi-Fi hiccups only go to the log and the daily count.</summary>
    public static bool IsWorthNotifying(Outage outage)
    {
        ArgumentNullException.ThrowIfNull(outage);
        return outage.Duration >= MinOutageToNotify;
    }

    /// <summary>
    /// Once a minute at least: looks at the camera and the phone for notices, writes the daily heartbeat when due,
    /// and sends what waits in the outbox.
    /// </summary>
    private async Task ClockAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var nap = MaxNap;
            try
            {
                var now = _clock.GetUtcNow();
                var lastFrameAt = _environment.LastFrameAt;
                if (_camera.Observe(lastFrameAt, now) is { } seen)
                {
                    Tell(seen, now);
                }

                var device = _environment.ReadDevice();
                foreach (var notice in _power.Observe(device, now))
                {
                    Tell(notice, now);
                }

                // Written down, not recomputed: otherwise the first one is always "the next one" and never goes out.
                var lastSent = _memory.LastDailyHeartbeat ?? (_memory.HeartbeatsSince ??= now);
                var plan = _schedule.Plan(now, lastSent);
                if (plan.SendAt <= now)
                {
                    Outbox.Enqueue(BotTexts.DailyHeartbeat(device, _environment.WatchingFor, CameraWatch.BlindSince(lastFrameAt, now), _memory.Armed, _environment.SeesPeople, OutagesSince(now - Day), _power.CutsSince(now - Day), plan, _environment.Zone));
                    _memory.LastDailyHeartbeat = now;
                    _log.Write(LogKind.Info, plan.Late ? "telegram: daily heartbeat written (late)" : "telegram: daily heartbeat written");
                }
                else if (plan.SendAt - now < nap)
                {
                    nap = plan.SendAt - now;
                }

                // A recording that ended on its own: the owner may be acting a scene and waiting to hear it is over.
                foreach (var finished in _recorder?.TakeFinished() ?? [])
                {
                    Outbox.Enqueue(BotTexts.RecordingFinished(finished));
                }

                if (_recorder?.Current is { } recording && recording.EndsAt - now < nap)
                {
                    nap = recording.EndsAt - now;
                }

                // The loop wakes at least once a minute and a check lasts one, so it is always awake to see the end coming.
                if (_check?.TakeFinished(now) is { } check)
                {
                    await TellAsync(check, cancellationToken).ConfigureAwait(false);
                }

                if (_check?.EndsAt is { } checkEnds && checkEnds - now < nap)
                {
                    nap = checkEnds - now;
                }

                if (Outbox.Count > 0)
                {
                    await Outbox.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                // The heartbeat is the proof of life: a fault here is logged, and the clock keeps going.
                _log.Write(LogKind.Error, $"telegram: clock failed: {error.GetType().Name}: {error.Message}");
            }

            try
            {
                await Task.Delay(nap, _clock, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Queues how a check went, with its best photo, or one of now if the model looked at none.</summary>
    private async Task TellAsync(PlacementResult check, CancellationToken cancellationToken)
    {
        var jpeg = check.Jpeg;
        if (jpeg is null)
        {
            try
            {
                jpeg = await _environment.TakePhotoAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                _log.Write(LogKind.Error, $"check: no photo: {error.GetType().Name}: {error.Message}");
            }
        }

        Outbox.Enqueue(jpeg is null ? BotTexts.CheckWithoutCamera : BotTexts.CheckFinished(check), jpeg);
        _log.Write(LogKind.Info, $"check: looked={check.Looked} seen={check.Seen} moved={(check.Moved ? "yes" : "no")}");
    }

    /// <summary>Queues a camera notice for the owner and leaves a line in the log, which outlives the queue.</summary>
    private void Tell(CameraNotice notice, DateTimeOffset now)
    {
        var (text, line) = notice switch
        {
            CameraNotice.Lost lost => (BotTexts.CameraLost(lost, now, _environment.Zone), $"camera: no frames since {lost.Since:yyyy-MM-ddTHH:mm:ssZ}; owner told"),
            CameraNotice.Back back => (BotTexts.CameraBack(back), $"camera: frames again after {back.Silence.TotalMinutes:0} min; owner told"),
            _ => throw new InvalidOperationException($"Unknown notice {notice.GetType().Name}"),
        };

        Outbox.Enqueue(text);
        _log.Write(LogKind.Info, line);
    }

    /// <summary>Queues a power notice for the owner and leaves a line in the log, which outlives the queue.</summary>
    private void Tell(PowerNotice notice, DateTimeOffset now)
    {
        var (text, line) = notice switch
        {
            PowerNotice.Lost lost => (BotTexts.PowerLost(lost, now, _environment.Zone), $"power: unplugged since {lost.Since:yyyy-MM-ddTHH:mm:ssZ}, battery {lost.BatteryPercent}%"),
            PowerNotice.Back back => (BotTexts.PowerBack(back), $"power: back after {back.Cut.Duration.TotalMinutes:0} min, battery {back.BatteryPercent}%"),
            PowerNotice.LowBattery low => (BotTexts.LowBattery(low), $"power: battery low, {low.BatteryPercent}% without charger"),
            PowerNotice.DozeExemptionLost => (BotTexts.DozeWarning, "power: battery optimization exemption lost"),
            _ => throw new InvalidOperationException($"Unknown notice {notice.GetType().Name}"),
        };

        Outbox.Enqueue(text);
        _log.Write(LogKind.Info, line);
    }

    private List<Outage> OutagesSince(DateTimeOffset since)
    {
        lock (_outages)
        {
            _outages.RemoveAll(o => o.End < since);
            return [.. _outages];
        }
    }
}
