using System.Diagnostics;
using System.Globalization;
using VigiaHud.Core.People;
using VigiaHud.Core.Recording;
using VigiaHud.Onnx;

namespace VigiaHud.Console;

/// <summary>
/// <c>personas</c>: the photos of the labelled recordings through a YOLOX person model, all of them or, with
/// <c>--movimiento si</c>, only those the phone would look at (<see cref="LookGate"/>, DECISIONS 029 and 033): how many visits and photos with somebody it sees, and in how many photos without
/// anybody it sees one. Numbers only: nothing of the pictures leaves the folder.
/// </summary>
public static class PeopleCommand
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    private static readonly double[] Levels = [0.2, 0.3, 0.4, 0.5, 0.6, 0.7];

    /// <summary>What the model said of one photo (nothing if it did not look), and whether there was somebody.</summary>
    private sealed record Look(TimeSpan Offset, float? Score, bool Person);

    private sealed record Watched(string Name, IReadOnlyList<PersonInterval> Visits, IReadOnlyList<Look> Looks)
    {
        public int VisitsSeen(double level) => Visits.Count(v => Looks.Any(l => v.Contains(l.Offset) && l.Score >= level));

        public int With => Looks.Count(l => l.Person);

        public int WithSeen(double level) => Looks.Count(l => l.Person && l.Score >= level);

        public int Without => Looks.Count(l => !l.Person);

        public int WithoutLooked => Looks.Count(l => !l.Person && l.Score is not null);

        public int WithoutSeen(double level) => Looks.Count(l => !l.Person && l.Score >= level);
    }

    public static int Run(Options options, TextWriter output)
    {
        options.Allow(argument: true, "seguro", "girar", "movimiento", "cada");
        var path = options.Model();
        var level = (options.Decimal("seguro") ?? 50) / 100;
        var (labelled, unlabelled) = JudgeCommand.Load(options);
        if (labelled.Count == 0)
        {
            output.WriteLine($"No hay grabaciones etiquetadas en {options.Folder}.");
            return 0;
        }

        using var network = new OnnxNetwork(path, threads: 4);
        var detector = Detector(network, path);
        var (gated, step) = (options.Choice("movimiento", "si", "no") == "si", options.Number("cada") ?? 1);
        var clock = new Stopwatch();
        var (watched, damaged) = JudgeCommand.Each(labelled, r => Watch(r, detector, options.Turn(), gated ? new LookGate() : null, step, clock));
        var photos = watched.Sum(w => w.Looks.Count(l => l.Score is not null));

        output.WriteLine(string.Create(Spanish,
            $"Modelo {Path.GetFileNameWithoutExtension(path)} · seguro al {level * 100:0} % o más · una foto cada {step} s, {(gated ? "solo si algo se mueve o ha pasado un minuto" : "todas")} · {clock.Elapsed.TotalMilliseconds / Math.Max(photos, 1):0} ms por foto en este PC"));
        output.WriteLine();
        output.WriteLine("| Grabación | Visitas vistas | Fotos con alguien vistas | Fotos sin nadie miradas | Fotos sin nadie en las que ve a alguien | Lo más seguro sin nadie |");
        output.WriteLine("|---|---|---|---|---|---|");
        foreach (var w in watched)
        {
            var worst = w.Looks.Where(l => !l.Person).Select(l => l.Score ?? 0).DefaultIfEmpty(0).Max();
            output.WriteLine(string.Create(Spanish,
                $"| {w.Name} | {w.VisitsSeen(level)} de {w.Visits.Count} | {w.WithSeen(level)} de {w.With} | {w.WithoutLooked} de {w.Without} | {w.WithoutSeen(level)} de {w.Without} | {worst * 100:0} % |"));
        }

        output.WriteLine();
        output.WriteLine("| Seguro al | Visitas vistas | Fotos con alguien vistas | Fotos sin nadie en las que ve a alguien |");
        output.WriteLine("|---|---|---|---|");
        foreach (var l in Levels)
        {
            output.WriteLine(string.Create(Spanish,
                $"| {l * 100:0} % | {watched.Sum(w => w.VisitsSeen(l))} de {watched.Sum(w => w.Visits.Count)} | {watched.Sum(w => w.WithSeen(l))} de {watched.Sum(w => w.With)} | {watched.Sum(w => w.WithoutSeen(l))} de {watched.Sum(w => w.Without)} |"));
        }

        if (unlabelled.Count > 0)
        {
            output.WriteLine();
            output.WriteLine($"Sin etiquetar, fuera de la prueba: {string.Join(", ", unlabelled)}.");
        }

        return JudgeCommand.TellDamaged(damaged, output);
    }

    private static YoloxPersonDetector Detector(INeuralNetwork network, string path)
    {
        try
        {
            return new YoloxPersonDetector(network);
        }
        catch (ArgumentException)
        {
            throw new UsageException($"{Path.GetFileName(path)} no es un modelo YOLOX.");
        }
    }

    private static Watched Watch((string Path, SequenceLabels Labels) recording, YoloxPersonDetector detector, int? turn, LookGate? gate, int step, Stopwatch clock)
    {
        using var reader = new SequenceReader(File.OpenRead(recording.Path));
        var looks = new List<Look>();
        foreach (var frame in reader.ReadFrames().Where((_, i) => i % step == 0))
        {
            var offset = frame.At - reader.Header.StartedAt;
            if (gate?.Observe(frame.Luma, frame.At) == LookReason.None)
            {
                looks.Add(new Look(offset, null, recording.Labels.HasPersonAt(offset)));
                continue;
            }

            var image = JpegReader.Read(frame.Jpeg).Turn(turn ?? reader.Header.SensorOrientation);
            clock.Start();
            var score = detector.Score(image);
            clock.Stop();
            looks.Add(new Look(offset, score, recording.Labels.HasPersonAt(offset)));
        }

        return new Watched(reader.Header.Name, recording.Labels.People, looks);
    }
}
