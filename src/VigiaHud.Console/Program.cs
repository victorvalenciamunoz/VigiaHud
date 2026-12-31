using VigiaHud.Console;

// dotnet run --project src/VigiaHud.Console -- <comando> [opciones]
// The owner reads what this prints, so it speaks Spanish; the code stays in English.
var output = System.Console.Out;
var error = System.Console.Error;
try
{
    var options = Options.Parse(args);
    return options.Command switch
    {
        "info" => InfoCommand.Run(options, output),
        "hoja" => SheetCommand.Run(options, output),
        "juzgar" => JudgeCommand.Run(options, output),
        "personas" => PeopleCommand.Run(options, output),
        _ => Usage(error),
    };
}
catch (UsageException problem)
{
    error.WriteLine(problem.Message);
    return 2;
}
catch (InvalidDataException problem)
{
    error.WriteLine($"La grabación está dañada: {problem.Message}");
    return 1;
}

static int Usage(TextWriter error)
{
    error.WriteLine("""
        Uso: dotnet run --project src/VigiaHud.Console -- <comando> [opciones]

          info                  lista las grabaciones: fotos, duración, etiquetas, tamaño y huella
          hoja <grabación>      página con las fotos para mirarlas y etiquetarlas, junto a la grabación
                [--desde mm:ss] [--hasta mm:ss] [--cada N]   un rato concreto, o una foto cada N segundos

          juzgar                pasa el detector por las grabaciones etiquetadas: detectadas, perdidas y falsas alarmas
                [--umbral 20] [--area 1] [--luz 60] [--seguidos 2] [--reducir 2] [--referencia anterior|fondo]
                [--aprendizaje 5] [--cada 1] [--cooldown 120] [--adelanto 5]
                (área, luz y aprendizaje en %; cada, cooldown y adelanto en segundos)

          personas <modelo>     pasa un modelo de personas (YOLOX) por las fotos de las grabaciones etiquetadas
                [--seguro 50] [--girar 0|90|180|270] [--movimiento si|no] [--cada 1]
                (seguro en %; sin --girar, como si el móvil estuviera de pie; con movimiento, solo mira las fotos en las
                que algo se mueve y una por minuto, como el móvil, que tiene una cada 2 s)
                <modelo> es el fichero .onnx o su nombre en %USERPROFILE%\.vigiahud\modelos (por ejemplo yolox_nano)

          --carpeta <ruta>      dónde están las grabaciones (por defecto %USERPROFILE%\.vigiahud\secuencias)

        <grabación> es el fichero .vseq o un trozo de su nombre (por ejemplo salida-1).
        """);
    return 2;
}
