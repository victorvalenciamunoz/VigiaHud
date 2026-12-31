using VigiaHud.Core.Bot;
using VigiaHud.Core.Device;
using VigiaHud.Core.Logging;
using VigiaHud.Core.People;
using VigiaHud.Core.Recording;
using VigiaHud.Core.Telegram;
using VigiaHud.Core.Tests.Support;

namespace VigiaHud.Core.Tests.Bot;

/// <summary>
/// The whole bot with a scripted Telegram: commands come in through polls and answers go out; the daily heartbeat
/// comes from the clock loop, the only one that waits on the clock while Telegram is quiet.
/// </summary>
public sealed class BotRunnerTests : IAsyncDisposable
{
    private const long Owner = 111_222_333;
    private const long Stranger = 999_888_777;
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("Test+1", TimeSpan.FromHours(1), "Test+1", "Test+1");

    // 09:00 local in the test zone is 08:00 UTC.
    private static readonly DateTimeOffset NineToday = new(2026, 10, 29, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeTelegramClient _telegram = new();
    private readonly MemoryLog _log = new();
    private readonly FakeEnvironment _environment = new();
    private readonly FakeMemory _memory = new();
    private readonly PlacementCheck _check = new();
    private readonly CancellationTokenSource _stop = new();
    private SteppingClock _clock = new(NineToday.AddHours(4));
    private readonly string _recordings = Path.Combine(Path.GetTempPath(), "vigiahud-tests", Guid.NewGuid().ToString("N"));
    private Recorder? _disposeRecorder;
    private Task? _run;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_run is not null)
        {
            await _run.WaitAsync(TimeSpan.FromSeconds(5));
        }

        _stop.Dispose();
        _disposeRecorder?.Dispose();
        if (Directory.Exists(_recordings))
        {
            Directory.Delete(_recordings, recursive: true);
        }
    }

    [Fact]
    public async Task Status_is_answered_with_the_device_and_the_last_heartbeat()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/estado")));

        Run();
        await SentAsync(1);

        Assert.Equal(
            "Vigilando desde hace 2 d 3 h. La cámara da fotos.\nArmado: si veo a alguien, te aviso.\nBatería 87 %, enchufado, 31,2 °C.\nÚltimo latido diario: hoy a las 09:00.",
            _telegram.Sent[0].Text);
    }

    [Fact]
    public async Task Disarming_and_arming_are_remembered_answered_and_logged()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/desarmar"))).Returns(Messages((Owner, "/estado"))).Returns(Messages((Owner, "/armar")));

        Run();
        await SentAsync(3);

        Assert.Equal(BotTexts.DisarmedNow, _telegram.Sent[0].Text);
        Assert.Contains("\nDesarmado: si veo a alguien, no te aviso.\n", _telegram.Sent[1].Text);
        Assert.Equal("Armado. Si veo a alguien, te aviso con una foto. Si ahora hay alguien a la vista, empiezo cuando pasen 5 min sin ver a nadie.", _telegram.Sent[2].Text);
        Assert.True(_memory.Armed);
        Assert.Contains(_log.Lines, l => l.Message == "telegram: answered /desarmar");
    }

    [Fact]
    public async Task A_disarm_from_hours_ago_is_not_obeyed_and_the_owner_hears_it()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(MessagesOf(NineToday, (Owner, "/desarmar")));

        Run();
        await SentAsync(1);

        Assert.True(_memory.Armed);
        Assert.Equal("Tu /desarmar de hoy a las 09:00 me ha llegado tarde y no lo he hecho: sigo armado. Si aún lo quieres, pídemelo otra vez.", _telegram.Sent[0].Text);
        Assert.Contains(_log.Lines, l => l.Message == "telegram: /desarmar came 240 min late; not obeyed");
        Assert.DoesNotContain(_log.Lines, l => l.Message.StartsWith("telegram: answered", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_arm_from_hours_ago_is_obeyed()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _memory.Armed = false;
        _telegram.Returns(MessagesOf(NineToday, (Owner, "/armar")));

        Run();
        await SentAsync(1);

        Assert.True(_memory.Armed);
        Assert.Equal(BotTexts.ArmedNow(true), _telegram.Sent[0].Text);
    }

    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    public async Task Ten_minutes_is_not_late_yet(int minutes, bool armed)
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(MessagesOf(_clock.GetUtcNow().AddMinutes(-minutes), (Owner, "/desarmar")));

        Run();
        await SentAsync(1);

        Assert.Equal(armed, _memory.Armed);
    }

    [Fact]
    public async Task A_disarm_already_obeyed_whose_answer_goes_out_late_is_confirmed()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _memory.Armed = false;
        _telegram.Returns(MessagesOf(NineToday, (Owner, "/desarmar")));

        Run();
        await SentAsync(1);

        Assert.Equal(BotTexts.DisarmedNow, _telegram.Sent[0].Text);
    }

    [Fact]
    public async Task A_check_or_a_recording_from_hours_ago_does_not_start()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(MessagesOf(NineToday, (Owner, "/probar"), (Owner, "/grabar 2 salida-1")));
        var recorder = NewRecorder();

        Run(recorder);
        await SentAsync(2);

        Assert.Equal("Tu /probar de hoy a las 09:00 me ha llegado tarde y no lo he hecho. Si aún lo quieres, pídemelo otra vez.", _telegram.Sent[0].Text);
        Assert.StartsWith("Tu /grabar de hoy a las 09:00 me ha llegado tarde", _telegram.Sent[1].Text);
        Assert.Null(_check.EndsAt);
        Assert.Null(recorder.Current);
    }

    [Fact]
    public async Task What_changes_nothing_is_answered_however_late()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(MessagesOf(NineToday, (Owner, "/foto"), (Owner, "/ayuda"), (Owner, "/grabar parar")));

        Run(NewRecorder());
        await SentAsync(3);

        Assert.Equal(["[foto] Foto de las 13:00.", BotTexts.Help, BotTexts.NotRecording], _telegram.Sent.Select(s => s.Text));
    }

    [Fact]
    public async Task A_stranger_cannot_disarm()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Stranger, "/desarmar"), (Owner, "/ayuda")));

        Run();
        await SentAsync(1);

        Assert.True(_memory.Armed);
    }

    [Fact]
    public async Task Somebody_seen_goes_out_at_once_with_the_photo_and_the_local_time()
    {
        await NewRunner().TellAsync(new Sighting(NineToday, [1, 2, 3]), CancellationToken.None);

        Assert.Equal([(Owner, "[foto] Hay alguien. Lo he visto a las 09:00.")], _telegram.Sent);
        Assert.Equal("people: owner told", Assert.Single(_log.Lines).Message);
    }

    [Fact]
    public async Task Somebody_seen_without_network_waits_in_the_outbox()
    {
        var runner = NewRunner();
        _telegram.FailsToSend(new TelegramUnavailableException("sendPhoto: No such host is known."));

        await runner.TellAsync(new Sighting(NineToday, [1, 2, 3]), CancellationToken.None);

        Assert.Empty(_telegram.Sent);
        Assert.Equal(1, runner.Outbox.Count);
        Assert.Equal("people: notice waiting for the network", Assert.Single(_log.Lines).Message);
    }

    [Fact]
    public async Task Disarmed_somebody_seen_is_not_told()
    {
        _memory.Armed = false;
        var runner = NewRunner();

        await runner.TellAsync(new Sighting(NineToday, [1, 2, 3]), CancellationToken.None);

        Assert.Empty(_telegram.Sent);
        Assert.Equal(0, runner.Outbox.Count);
        Assert.Equal("people: disarmed; owner not told", Assert.Single(_log.Lines).Message);
    }

    [Fact]
    public async Task A_check_asks_to_cross_and_a_minute_later_answers_with_the_best_photo()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/probar")));

        Run();
        await SentAsync(1);
        var started = _clock.GetUtcNow();
        _check.Observe(new PersonLook(0.8f, LookReason.Motion), started.AddSeconds(20), () => [1]);
        await _clock.WaitForTimersAsync(1);
        _clock.Advance(PlacementCheck.Length);
        await SentAsync(2);

        Assert.Equal("Cruza ahora por delante de la cámara, como lo haría alguien que entra. En 1 min te digo si te he visto.", _telegram.Sent[0].Text);
        Assert.Equal("[foto] Te he visto, pero solo en una foto. Desde aquí, y con esta luz, puedo avisarte, aunque con poco margen. Repite con /probar y, si vuelve a salir una sola, prueba a mover el móvil para que se vea más trozo de la habitación.", _telegram.Sent[1].Text);
        Assert.Contains(_log.Lines, l => l.Message == "check: looked=1 seen=1 moved=yes");
    }

    [Theory]
    [InlineData(true, "[foto] No se ha movido nada.")]
    [InlineData(false, "No he podido hacer la prueba: la cámara no da fotos.")]
    public async Task A_check_with_nothing_looked_at_shows_the_room_as_it_is_now(bool camera, string start)
    {
        _memory.LastDailyHeartbeat = NineToday;
        _environment.Photo = camera ? _environment.Photo : null;
        _telegram.Returns(Messages((Owner, "/probar")));

        Run();
        await SentAsync(1);
        await _clock.WaitForTimersAsync(1);
        _clock.Advance(PlacementCheck.Length);
        await SentAsync(2);

        Assert.StartsWith(start, _telegram.Sent[1].Text);
    }

    [Fact]
    public async Task Without_a_model_there_is_no_check()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _environment.SeesPeople = false;
        _telegram.Returns(Messages((Owner, "/probar")));

        Run();
        await SentAsync(1);

        Assert.Equal("No puedo hacer la prueba: ahora no sé reconocer personas.", _telegram.Sent[0].Text);
        Assert.Null(_check.EndsAt);
    }

    [Fact]
    public async Task Whoever_is_seen_during_a_check_is_the_owner_trying_and_gets_no_notice()
    {
        _check.Start(NineToday);

        await NewRunner().TellAsync(new Sighting(NineToday.AddSeconds(10), [1]), CancellationToken.None);

        Assert.Empty(_telegram.Sent);
    }

    [Fact]
    public async Task Photo_is_answered_with_a_picture_and_its_local_time()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/foto")));

        Run();
        await SentAsync(1);

        Assert.Equal((Owner, "[foto] Foto de las 13:00."), _telegram.Sent[0]);
    }

    [Fact]
    public async Task Photo_without_a_ready_camera_says_so()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _environment.Photo = null;
        _telegram.Returns(Messages((Owner, "/foto")));

        Run();
        await SentAsync(1);

        Assert.Equal(BotTexts.CameraNotReady, _telegram.Sent[0].Text);
    }

    [Fact]
    public async Task A_photo_that_never_gets_through_is_given_up_told_and_does_not_block_the_next_command()
    {
        _memory.LastDailyHeartbeat = NineToday;
        var commands = Messages((Owner, "/foto"), (Owner, "/ayuda"));
        for (var i = 0; i < TelegramPoller.MaxAttempts; i++)
        {
            _telegram.Returns(commands).FailsToSend(new TelegramUnavailableException("sendPhoto: no answer in 60 s"));
        }

        Run();
        // The clock loop holds one timer of a minute; each failed photo adds the poller's wait.
        for (var attempt = 1; attempt < TelegramPoller.MaxAttempts; attempt++)
        {
            await _clock.WaitForTimersAsync(attempt + 1);
            _clock.Advance(TimeSpan.FromSeconds(2));
        }

        await SentAsync(2);

        Assert.Equal(
            ["No he podido contestar a tu /foto de hoy a las 13:00: lo he intentado 3 veces. Pídemelo otra vez.", BotTexts.Help],
            _telegram.Sent.Select(s => s.Text));
    }

    [Fact]
    public async Task A_stranger_gets_nothing_and_leaves_a_line_in_the_log()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Stranger, "/foto"), (Owner, "/ayuda")));

        Run();
        await SentAsync(1);

        Assert.Equal([(Owner, BotTexts.Help)], _telegram.Sent);
        Assert.Contains(_log.Lines, l => l.Message.Contains("ignored message from chat 999888777"));
        Assert.Contains(_log.Lines, l => l.Message == "telegram: answered /ayuda");
    }

    [Fact]
    public async Task Each_answer_leaves_a_line_without_the_owners_words()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/estado"), (Owner, "/foto"), (Owner, "mi clave es 1234")));

        Run();
        await SentAsync(3);

        Assert.Equal(
            ["telegram: answered /estado", "telegram: answered /foto", "telegram: answered other text"],
            _log.Lines.Select(l => l.Message).Where(m => m.StartsWith("telegram: answered", StringComparison.Ordinal)));
        Assert.DoesNotContain(_log.Lines, l => l.Message.Contains("1234"));
    }

    [Fact]
    public async Task The_daily_heartbeat_goes_out_at_nine_and_is_remembered()
    {
        _clock = new SteppingClock(NineToday.AddSeconds(-30));
        _memory.LastDailyHeartbeat = NineToday.AddDays(-1);

        Run();
        await _clock.WaitForTimersAsync(1);
        Assert.Empty(_telegram.Sent);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await SentAsync(1);

        Assert.StartsWith("Sigo vivo.\nVigilando desde hace 2 d 3 h.", _telegram.Sent[0].Text);
        Assert.Equal(NineToday, _memory.LastDailyHeartbeat);
        Assert.Contains(_log.Lines, l => l.Message == "telegram: daily heartbeat written");
    }

    [Fact]
    public async Task The_first_heartbeat_ever_goes_out_at_the_next_nine()
    {
        _clock = new SteppingClock(NineToday.AddSeconds(-30));

        Run();
        await _clock.WaitForTimersAsync(1);
        Assert.Empty(_telegram.Sent);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await SentAsync(1);

        Assert.StartsWith("Sigo vivo.\n", _telegram.Sent[0].Text);
        Assert.Equal(NineToday, _memory.LastDailyHeartbeat);
    }

    [Fact]
    public async Task The_first_heartbeat_ever_missed_by_a_restart_goes_out_late()
    {
        _clock = new SteppingClock(NineToday.AddMinutes(90));
        _memory.HeartbeatsSince = NineToday.AddHours(-12);

        Run();
        await SentAsync(1);

        Assert.StartsWith("Sigo vivo (con retraso: a las 09:00 no pude).", _telegram.Sent[0].Text);
    }

    [Fact]
    public async Task A_missed_heartbeat_goes_out_on_start_marked_late()
    {
        _clock = new SteppingClock(NineToday.AddMinutes(90));
        _memory.LastDailyHeartbeat = NineToday.AddDays(-2);

        Run();
        await SentAsync(1);

        Assert.StartsWith("Sigo vivo (con retraso: a las 09:00 no pude).", _telegram.Sent[0].Text);
        Assert.Contains(_log.Lines, l => l.Message == "telegram: daily heartbeat written (late)");
    }

    [Fact]
    public async Task A_heartbeat_without_network_waits_in_the_outbox_and_goes_out_later_saying_so()
    {
        _clock = new SteppingClock(NineToday);
        _memory.LastDailyHeartbeat = NineToday.AddDays(-1);
        // Three minutes without network: the flushes at 09:00, 09:01 and 09:02 fail, the one at 09:03 goes out.
        for (var i = 0; i < 3; i++)
        {
            _telegram.FailsToSend(new TelegramUnavailableException("sendMessage: No such host is known."));
        }

        Run();
        await _clock.WaitForTimersAsync(1);
        Assert.Empty(_telegram.Sent);
        for (var minute = 1; minute <= 3; minute++)
        {
            await _clock.WaitForTimersAsync(minute);
            _clock.Advance(TimeSpan.FromMinutes(1));
        }

        await SentAsync(1);
        Assert.StartsWith("(Con retraso: es de hoy a las 09:00.)\nSigo vivo.", _telegram.Sent[0].Text);
    }

    [Fact]
    public async Task Ten_minutes_without_charger_bring_the_power_notice_with_the_margin()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _environment.Device = new DeviceStatus(84, false, 25.0, true);

        Run();
        for (var minute = 1; minute <= 10; minute++)
        {
            await _clock.WaitForTimersAsync(minute);
            Assert.Empty(_telegram.Sent);
            _clock.Advance(TimeSpan.FromMinutes(1));
        }

        await SentAsync(1);
        Assert.Equal(
            "Sin corriente desde hoy a las 13:00: se ha desenchufado el cargador o se ha ido la luz. Batería al 84 %, unas 12 h de margen.",
            _telegram.Sent[0].Text);
        Assert.Contains(_log.Lines, l => l.Message.StartsWith("power: unplugged since", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_silent_camera_is_told_after_five_minutes_and_again_when_it_comes_back()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _environment.StoppedAt = _clock.GetUtcNow();

        Run();
        for (var minute = 1; minute <= 5; minute++)
        {
            await _clock.WaitForTimersAsync(minute);
            Assert.Empty(_telegram.Sent);
            _clock.Advance(TimeSpan.FromMinutes(1));
        }

        await SentAsync(1);
        Assert.StartsWith("La cámara no da fotos desde hoy a las 13:00", _telegram.Sent[0].Text);

        await _clock.WaitForTimersAsync(6);
        _environment.StoppedAt = null;
        _clock.Advance(TimeSpan.FromMinutes(1));
        await SentAsync(2);
        Assert.Equal("La cámara vuelve a dar fotos. Estuve 6 min sin vigilar.", _telegram.Sent[1].Text);
        Assert.Equal(
            ["camera: no frames since 2026-10-29T12:00:00Z; owner told", "camera: frames again after 6 min; owner told"],
            _log.Lines.Select(l => l.Message).Where(m => m.StartsWith("camera:", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Status_and_heartbeat_do_not_claim_to_watch_without_frames()
    {
        _clock = new SteppingClock(NineToday);
        _memory.LastDailyHeartbeat = NineToday.AddDays(-1);
        _environment.StoppedAt = NineToday.AddMinutes(-2);
        _telegram.Returns(Messages((Owner, "/estado")));

        Run();
        await SentAsync(2);

        Assert.All(_telegram.Sent, s => Assert.Contains("Ojo: no estoy vigilando. La cámara no da fotos desde hoy a las 08:58.", s.Text));
    }

    [Fact]
    public async Task A_lost_exemption_is_told_as_soon_as_the_bot_starts()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _environment.Device = new DeviceStatus(87, true, 31.2, false);

        Run();
        await SentAsync(1);

        Assert.Equal(BotTexts.DozeWarning, _telegram.Sent[0].Text);
        Assert.Contains(_log.Lines, l => l.Message == "power: battery optimization exemption lost");
    }

    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    [InlineData(600, true)]
    public void Only_outages_of_five_minutes_or_more_get_a_message(int seconds, bool expected)
    {
        var outage = new Outage(NineToday, NineToday.AddSeconds(seconds), 3, "no network");

        Assert.Equal(expected, BotRunner.IsWorthNotifying(outage));
    }

    [Fact]
    public async Task Record_starts_a_recording_and_says_so()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/grabar 2 salida-1")));
        var recorder = NewRecorder();

        Run(recorder);
        await SentAsync(1);

        Assert.Equal("Grabo «salida-1» durante 2 min, una foto por segundo. Te aviso al terminar.", _telegram.Sent[0].Text);
        Assert.Equal("salida-1", recorder.Current?.Name);
        Assert.Contains(_log.Lines, l => l.Message == "telegram: answered /grabar");
    }

    [Fact]
    public async Task A_recording_that_ends_on_its_own_is_told_by_the_clock()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/grabar 30s salida-1")));

        Run(NewRecorder());
        await SentAsync(1);
        await _clock.WaitForTimersAsync(1);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await SentAsync(2);

        Assert.Equal("Grabación «salida-1» terminada sin fotos: la cámara no las daba. Mira el registro.", _telegram.Sent[1].Text);
    }

    [Fact]
    public async Task Stop_cuts_the_recording_and_answers_with_what_it_kept()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/grabar 2 salida-1"), (Owner, "/grabar parar"), (Owner, "/grabar parar")));
        var recorder = NewRecorder();

        Run(recorder);
        await SentAsync(3);

        Assert.StartsWith("Grabación «salida-1» ", _telegram.Sent[1].Text);
        Assert.Equal(BotTexts.NotRecording, _telegram.Sent[2].Text);
        Assert.Null(recorder.Current);
        Assert.Contains(_log.Lines, l => l.Message == "telegram: answered /grabar parar");
    }

    [Fact]
    public async Task Record_alone_or_wrong_explains_itself_even_without_a_recorder()
    {
        _memory.LastDailyHeartbeat = NineToday;
        _telegram.Returns(Messages((Owner, "/grabar"), (Owner, "/grabar 13h"), (Owner, "/grabar 2")));

        Run();
        await SentAsync(3);

        Assert.Equal(
            [BotTexts.RecordingUsage, BotTexts.RecordingProblem(RecordingProblem.TooLong), BotTexts.RecordingUnavailable],
            _telegram.Sent.Select(s => s.Text));
    }

    private Recorder NewRecorder()
    {
        var recorder = new Recorder(_recordings, _clock, _log, () => 4_800_000_000);
        _disposeRecorder = recorder;
        return recorder;
    }

    private void Run(Recorder? recorder = null)
    {
        _environment.Now = _clock.GetUtcNow;
        _run = NewRunner(recorder).RunAsync(_stop.Token);
    }

    private BotRunner NewRunner(Recorder? recorder = null) =>
        new(_telegram, Owner, _environment, _memory, _clock, _log, recorder: recorder, check: _check);

    private async Task SentAsync(int count)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (_telegram.Sent.Count < count)
        {
            await Task.Delay(10, deadline.Token);
        }
    }

    /// <summary>Messages sent just now.</summary>
    private UpdateBatch Messages(params (long Chat, string Text)[] messages) => MessagesOf(_clock.GetUtcNow(), messages);

    private static UpdateBatch MessagesOf(DateTimeOffset sentAt, params (long Chat, string Text)[] messages) =>
        new([.. messages.Select((m, i) => new IncomingMessage(100 + i, m.Chat, m.Text, sentAt))], 100 + messages.Length);

    private sealed class FakeEnvironment : IBotEnvironment
    {
        public TimeZoneInfo Zone => BotRunnerTests.Zone;

        public TimeSpan WatchingFor => TimeSpan.FromHours(51);

        /// <summary>The camera streams all along unless a test stops it at an instant.</summary>
        public DateTimeOffset? StoppedAt { get; set; }

        public Func<DateTimeOffset> Now { get; set; } = () => default;

        public DateTimeOffset LastFrameAt => StoppedAt ?? Now();

        public bool SeesPeople { get; set; } = true;

        public byte[]? Photo { get; set; } = [0xFF, 0xD8, 0xFF, 0xD9];

        public DeviceStatus Device { get; set; } = new(87, true, 31.2, true);

        public DeviceStatus ReadDevice() => Device;

        public Task<byte[]?> TakePhotoAsync(CancellationToken cancellationToken) => Task.FromResult(Photo);
    }

    private sealed class FakeMemory : IBotMemory
    {
        public DateTimeOffset? LastDailyHeartbeat { get; set; }

        public DateTimeOffset? HeartbeatsSince { get; set; }

        public bool Armed { get; set; } = true;
    }
}
