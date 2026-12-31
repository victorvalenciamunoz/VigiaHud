# Estado

**Fase actual: 3 — Detectar personas** (une las antiguas 3 y 4 desde el 2026-12-27). Ver `PLAN.md`; lo decidido con el
autor, en `DECISIONS.md` 024 y 028.

Las fases 1 (que sobreviva) y 2 (Telegram) están cerradas; su historia completa está en `docs/historia.md`.

## Fase 3 — Detectar personas (desde el 2026-11-04)

### Qué funciona

- Margen de batería de los avisos al 7 % por hora, medido una noche entera con el modelo (`PowerWatch.BatteryPercentPerHour`): con el
  84 % el aviso de corriente perdida dice "unas 12 h de margen".
- `VigiaHud.Core.Motion.LumaImage`: la imagen en gris (el plano Y de la cámara) y `Reduce`, que la encoge haciendo la
  media redondeada de cada bloque, salta el relleno de final de fila de los búferes de Android y descarta lo que no
  llena un bloque. 320×240 pasa a 160×120 para grabar.
- `VigiaHud.Core.Recording` (DECISIONS 024):
  - Formato de las grabaciones (`.vseq`): `SequenceWriter` escribe la cabecera (`SequenceHeader`: nombre, inicio,
    tamaños, montaje del sensor, cadencia) y cada fotograma (`SequenceFrame`: instante, imagen gris comprimida sin
    pérdida y JPEG en color) de una vez y a disco. `SequenceReader` los lee de uno en uno; un fichero cortado a mitad
    de un fotograma se lee hasta el último entero y lo dice (`Truncated`); cualquier otro daño dice qué fotograma.
  - `RecordingCommand` lee `/grabar 2 salida-1`, `/grabar 90s`, `/grabar 8h casa-vacia`, `/grabar parar` y
    `/grabar` solo (cómo se usa). De 10 s a 12 h; el nombre, una palabra en minúsculas con letras sin tilde, números y
    guiones, hasta 40 caracteres, porque va en el nombre del fichero.
  - `Recorder`: una grabación cada vez, en `aaaaMMdd-HHmmssZ-nombre.vseq`. Guarda un fotograma por segundo de los que
    la cámara ya da (15 por segundo), sin tocar la vigilancia. Se para sola al acabar su tiempo, con menos de 1,5 GB
    libres, si falla una escritura o al pararse la vigilancia; cada inicio y final deja una línea `record:` en el
    registro.
- Bot: `/grabar` (`BotCommand.Record`, `BotDecision.Record`). Contesta al empezar ("Grabo «salida-1» durante 2 min,
  una foto por segundo. Te aviso al terminar."), si ya hay otra en marcha, si falta espacio y si se corta. El reloj de
  `BotRunner` avisa cuando termina sola, con las fotos y el tamaño. `/ayuda` la incluye. Sin grabador, `/grabar` dice
  que ahora no puede grabar.
- En el móvil (paso 1.2): `WatchService` crea el `Recorder` en `files/recordings` (almacenamiento privado, con el
  espacio libre leído con `StatFs`) y se lo pasa al bot y a `CameraCapturer`. La cámara le pregunta en cada fotograma
  si toca grabar; si toca, una sola copia de los planos y un solo JPEG sirven a la vigilancia y a la grabación.
- `scripts/pull-recordings.ps1` trae las grabaciones a `%USERPROFILE%\.vigiahud\secuencias\` byte a byte
  (`adb exec-out`), comprueba tamaño y SHA-256 contra el móvil y solo entonces las borra de allí (`-Keep` las deja).
  Deja en el móvil la que aún se está escribiendo y se niega a copiar dentro del repo.
- Etiquetas (DECISIONS 025): `SequenceLabels` lee el `.txt` que va junto a cada grabación (`persona 00:12-00:31` por
  tramo con alguien, `#` para comentarios; sin fichero, sin etiquetar; sin líneas `persona`, sin nadie) y dice en qué
  línea está el error. `PersonInterval.Contains` cuenta enteros el primer y el último segundo del tramo.
  `SequenceSummary` resume una grabación: fotos, duración, hueco máximo, si está cortada, tamaño y SHA-256.
- `VigiaHud.Console` (`dotnet run --project src/VigiaHud.Console -- <comando>`), con las grabaciones por defecto en
  `%USERPROFILE%\.vigiahud\secuencias\`:
  - `info`: la tabla Markdown de `docs/secuencias.md`, con las grabaciones dañadas o las etiquetas mal escritas
    señaladas (y código de salida 1).
  - `hoja <grabación>`: una página junto a la grabación, con las fotos dentro, para mirarlas y etiquetarlas tocando
    cada foto con alguien (con Mayúsculas, todas desde el toque anterior); las marcadas seguidas son un tramo y COPIAR
    da las líneas del `.txt`. Lo ya etiquetado que la hoja no enseña se conserva. Como mucho 600 fotos repartidas;
    `--desde`, `--hasta` y `--cada N` para un rato concreto. Cuenta como persona cualquier parte del cuerpo. ACLARAR
    sube el brillo de las miniaturas (×3, ×6) para ver las grabaciones oscuras.
- `docs/secuencias.md`: cómo se graba y se etiqueta, las escenas del lote 1 y la lista de grabaciones.
- Detector (DECISIONS 026): `MotionDetector` en `VigiaHud.Core.Motion` encoge cada foto gris a 80×60, la compara con la
  anterior o con un fondo que aprende despacio, descuenta la mediana del cambio de brillo, cuenta los píxeles que
  pasan el umbral fuera de las zonas ignoradas (`MotionMask`) y decide `Still`, `Changed`, `Motion` (área mínima
  durante N fotos seguidas) o `LightChange` (casi toda la imagen). Sus valores (`MotionSettings`) son de partida.
- Juez (DECISIONS 027): `MotionJudge` en `VigiaHud.Core.Judge` pasa una grabación por el detector como el móvil y la
  cruza con sus etiquetas: avisos (con cooldown), tramos detectados (con margen de adelanto y de cola) y falsas
  alarmas. `juzgar` en la consola saca la tabla de todas las grabaciones etiquetadas, con los valores que se le den
  (`--umbral`, `--area`, `--seguidos`, `--referencia fondo`, `--cada 2`, `--cooldown`, `--adelanto`…).
- Detector de personas (DECISIONS 029 y 031): `YoloxPersonDetector` en `VigiaHud.Core.People` recibe una foto en color y
  derecha (`RgbImage`, que sabe girarse) y dice de 0 a 1 cuánto de seguro está de que hay alguien. El motor va
  detrás de `INeuralNetwork`; `OnnxNetwork` (`src/Onnx`) es el mismo en la consola y en la app. `personas yolox_nano` lo
  pasa por las grabaciones etiquetadas.
- En el móvil (DECISIONS 032): si está `files/models/yolox_nano.onnx`, `PersonScan` recibe una foto cada 2 s y deja una
  línea `people:` por minuto: miradas (`photos`), sin nada que se mueva (`quiet`), tiempos y lo más seguro que ha estado. De
  momento solo apunta. El modelo sigue fuera del repo y se copia a mano (`MOVIL.md`, 6).
- El movimiento despierta al modelo (DECISIONS 033): `LookGate` elige las fotos en las que algo ha cambiado desde la anterior
  y una por minuto aunque nada se mueva. `personas yolox_nano --cada 2 --movimiento si` lo prueba con las grabaciones.
- Cuando el modelo está seguro al 50 % o más, `SightingKeeper` deja la línea `people: somebody seen, 87% sure, photo …` y guarda
  esa foto en `files/people` (las 200 últimas), una por visita (DECISIONS 034).
- Aviso por Telegram (DECISIONS 035): si está armado, esa foto sale al momento con "Hay alguien. Lo he visto a las 13:53."; sin
  red espera en la cola. `/armar` y `/desarmar` se recuerdan aunque el móvil se reinicie; de fábrica, armado. `/estado` y el
  mensaje de cada mañana dicen siempre si está armado y si ahora mismo sabe reconocer personas.
- Comprobación al colocar el móvil (DECISIONS 036): `/probar` pide cruzar y al minuto contesta con la mejor foto y con si se
  ha visto a alguien. No ajusta nada.

### Qué falta

- [x] Paso 1 — Grabar secuencias en el móvil y traerlas al PC (2026-11-04):
  - [x] 1.1 En Core: imagen gris pequeña, formato de las grabaciones, `/grabar` y el grabador; margen de batería al
    5,3 %/h.
  - [x] 1.2 En el móvil: el grabador en el servicio de vigilancia, el script que trae las grabaciones al PC y la
    prueba de 1 min con su tamaño y su CPU.
- [x] Paso 2 — Mirar y etiquetar las grabaciones:
  - [x] La consola con `info` y `hoja`, y el formato de las etiquetas (2026-11-04).
  - [x] Lote 1 completo con las 8 grabaciones que hay; las que faltaban salen del plan (2026-12-28, DECISIONS 037).
- [x] Paso 3 — Detector y juez en el PC:
  - [x] 3.1 El detector en Core (2026-11-07).
  - [x] 3.2 El juez (avisos, cooldown, aciertos y fallos) y `juzgar`; primera tabla (2026-11-07).
  - [x] 3.3 Valores fijos y sensibles para el movimiento, que solo despierta al modelo; sin `barrer` a fondo ni máscaras
    (DECISIONS 028): umbral 10, área 0,5 %, una foto (2026-12-28, DECISIONS 033).
- [x] Paso 4 — El modelo de personas en el PC (DECISIONS 029):
  - [x] Comparar opciones y pasar D-FINE-N y YOLOX (Nano y Tiny) por las 8 grabaciones con `personas` (2026-12-27).
  - [x] El autor elige YOLOX-Nano (2026-12-27).
  - [x] Pasarlo de la consola a Core, con sus tests (2026-12-28, DECISIONS 031).
- [x] Paso 5 — El modelo en el OPPO: cuánto tarda y cuánto gasta. El límite era 5,8 %/h y la app por debajo del 25 % de
  un núcleo (DECISIONS 024); con esa medida se revisa y se decide si el movimiento hace falta.
  - [x] Motor en la app, tiempo y CPU (2026-12-28): 0,29 s por foto; la app pasa del 17-19 % al 34-35 % de un núcleo.
  - [x] Batería con el modelo cada 2 s (2026-12-28): 7,6 %/h, por encima del límite; la app, al 38 % de un núcleo.
  - [x] Ve a alguien en el móvil (2026-12-28): 95 % al cruzar el autor. En la medida de batería, 1-3 %
    casi siempre y 69-91 % en 6 minutos sueltos: probablemente gente de verdad, según el autor; sin foto guardada no se puede confirmar.
  - [x] El autor decide: movimiento delante, con una foto de repaso cada minuto (2026-12-28, DECISIONS 033). La app baja al
    18-21 % de un núcleo, dentro del límite.
  - [x] Batería con el movimiento delante (2026-12-28): 6,4 %/h; unos 5,3 con la habitación tranquila y unos 8 con gente.
  - [x] El autor da por bueno el gasto, aunque la media pase del límite de 5,8 %/h (2026-12-28).
  - [x] Una noche quieta gastó 7,2 %/h, no 5,3: el margen de los avisos de batería pasa a 7 %/h (2026-12-29).
  - [x] En su sitio y con luz (2026-12-28): al cruzar el autor, 82-87 %; sin movimiento, solo la foto de repaso de cada minuto.
- [x] Paso 6 — En la vigilancia: movimiento, modelo y cooldown; primero solo registro y foto guardada, después el aviso:
  - [x] 6.1 Registro y foto guardada, en el código (2026-12-28).
  - [x] 6.2, primera parte: un aviso por visita (decidido por el autor) y la cola del bot admite fotos (2026-12-28).
  - [x] 6.2, segunda parte: el aviso por Telegram, `/armar` y `/desarmar`, en el código (2026-12-28).
  - [x] 6.3 En el OPPO (2026-12-28): armado, aviso con la foto derecha; desarmado, foto guardada y ningún aviso. El autor da por
    buenos el texto y el tamaño de la foto.
- [x] Paso 7 — Comprobación al colocar el móvil, pedida por Telegram:
  - [x] 7.1 `/probar`, en el código (2026-12-28, DECISIONS 036).
  - [x] 7.2 En el OPPO (2026-12-28): en un sitio bueno dice que sí y en uno malo que no.
- [ ] Paso 8 — Juez de la fase (DECISIONS 037 y 039); resultados aquí:
  - [x] Criterio (2026-12-29): 1 aviso falso como mucho en 7 días; le ve en los 3 `/probar` de cerca y en 2 de los 3 de lejos o
    sentado.
  - [x] En casa del autor, con luz (2026-12-29): **le ve en los 6 `/probar`** (hacían falta los 3 de cerca y 2 de los 3 de lejos o
    sentado). Fotos con él, de las miradas: 1 de 4, 1 de 4, 1 de 3, 3 de 8, 3 de 6 y 4 de 12. En tres sale en una sola foto: un
    cruce rápido deja poco margen.
  - [ ] 7 días seguidos en casa del autor, con vida normal, **del 2026-12-29 a las 12:06 UTC al 2027-01-05**: cada foto guardada
    sin nadie es un aviso falso. Traerlas al PC cada día (caben 200). Avisos falsos hasta ahora: 0.
    Corte de menos de un minuto el 2026-12-31 a las 08:33 UTC, al instalar el arreglo del latido.
  - Adelanto (2026-12-29), en otra habitación, con el móvil en el suelo y desarmado: 4 fotos guardadas en media hora (64-68 %), las 4
    con alguien de verdad, aunque solo se le ven las piernas al fondo. No cuenta para los 7 días.

**Para seguir (2026-12-29):** de la fase solo faltan los 7 días del paso 8, ya en marcha; al acabar, resultado aquí y PR 21 fuera de
borrador. El OPPO tiene instalada en Release la versión de `8acaf94` (2026-12-31); se actualiza solo con `adb install -r` (`MOVIL.md`, 6 y 7).

**Latido diario que no salía (2026-12-31, DECISIONS 040):** arreglado e instalado en el OPPO. Falta ver llegar el del 2027-01-01 a
las 09:00.

### Cómo se validó

- Primer latido diario (2026-12-31): 2 tests nuevos; el que reproduce el fallo fallaba antes. 507 en verde, solución con 0 avisos.
  En el OPPO, con `adb install -r`: la vigilancia volvió sola, con las 45 fotos y los ajustes, y `bot_heartbeats_since` quedó
  guardado. Sin ver aún el latido.
- Fallos pequeños y margen al 7 % (2026-12-29): 15 tests nuevos (`BotRunnerTests`, `OutboxTests`, `LogReaderTests`), 505 en
  verde, solución con 0 avisos; los que reproducen cada fallo fallaban antes. Consola, con opciones mal escritas y una copia de
  grabación estropeada: lo dice y sigue. En el OPPO, abrir y cerrar la app cinco veces dejaba una pantalla viva cada vez (4 en
  las cuatro que se pudieron contar); ahora no pasa de 2. PARAR, INICIAR y volver a la app se reflejan. Las órdenes tardías solo están probadas con tests.
- Paso 7 (2026-12-28): 16 tests nuevos (`PlacementCheckTests`, `BotRunnerTests`, textos), 490 en verde, solución con 0
  avisos. En el OPPO, en un sitio bueno: 1 foto con el autor (84 %) de 8 miradas, sin aviso normal; tras verlo, mensaje más claro.
  En un sitio malo, a propósito: se mueve algo, 0 de 8 (17 % como mucho) y dice que desde ahí no avisaría. Sin ver en el móvil: el
  mensaje nuevo de cuando sale una sola foto.
- Paso 6, registro, aviso y armado (2026-12-28): 23 tests nuevos (`SightingKeeperTests`, `PersonScanTests`, `OutboxTests`,
  `BotRunnerTests`, textos), 474 en verde, solución con 0 avisos. En el OPPO: armado, visto al 85 % y avisado en menos
  de 1 s; desarmado, visto al 81 %, foto guardada y `disarmed; owner not told`. Dos cruces con 2 min entre ellos, un solo aviso.
- Paso 5, movimiento delante (2026-12-28): 7 tests nuevos (`LookGateTests`, `PersonScanTests`), 451 en verde, solución con 0
  avisos. En las grabaciones, a una foto cada 2 s, ve las mismas visitas y fotos que mirándolas todas; en la vacía mira 1 de
  30. Instalado en el OPPO por wifi sin perder datos: 1 foto mirada y 29 quietas por minuto, con el objetivo tapado.
- Paso 5, batería con el movimiento delante (2026-12-28): 2 h 30 min en su sitio, del 58 al 42 %, sin una foto saltada ni
  fallida. En la hora con más detecciones había gente de verdad, según las fotos de muestra. Después, instalada por wifi la versión
  de los pasos 6 y 7 sin perder datos.
- Paso 5, batería (2026-12-28): 2 h 30 min desenchufado con la pantalla apagada, del 55 al 36 %; 150 minutos seguidos sin
  una foto saltada ni fallida. Leída por wifi cada media hora y comprobada con los latidos del registro. Sin código nuevo.
- Paso 5, tiempo y CPU (2026-12-28): 11 tests nuevos (`PersonScanTests` y colores de la cámara), 444 en verde, solución con 0
  avisos. ONNX Runtime 1.28.0 da las mismas 480 puntuaciones que la 1.32.0. En el OPPO, comparadas seis configuraciones del
  motor y la app en Debug y en Release (`verificacion/2026-12-28-fase3-paso5-modelo-en-el-movil.md`); la única conexión de la
  app es con Telegram. Una instalación mal hecha borró los datos de la app en el móvil; repuestos salvo el registro viejo.
- Fallos medianos y modelo en Core (2026-12-28): 32 tests nuevos, 433 en verde, y solución compilada con 0 avisos.
  Los tres que reproducen los fallos del juez, del sondeo y del bot fallaban antes del arreglo. YOLOX-Nano da en Core
  las mismas 480 puntuaciones que daba en la consola, foto a foto. En el OPPO, provocadas: tras una foto sin respuesta
  y otra cancelada, la siguiente sale grande (`verificacion/2026-12-28-fase3-foto-fallida.md`).
- Fallos importantes de la revisión (2026-12-27): 15 tests nuevos (`CameraWatchTests`, textos y `BotRunnerTests`), 401 en
  verde, y solución compilada con la app y 0 avisos. En el OPPO, provocados: cámara sin fotos 6 min, apertura que no
  contesta, bot que no arranca y permiso de cámara quitado; aguantó los cuatro y los avisos llegaron
  (`verificacion/2026-12-27-fase3-camara-muda.md`).
- Paso 4, comparación (2026-12-27): `personas` con los cuatro ficheros sobre las 8 grabaciones, y D-FINE-N y YOLOX con una
  foto pública conocida, para ver que estaban bien conectados. Tabla en DECISIONS 029. Sin tests nuevos: es código de
  prueba en la consola; el del modelo elegido pasará a Core con los suyos.

- Paso 1.1: 87 tests nuevos.
  - `LumaImageTests`: medias redondeadas, relleno de fila, bordes que no llenan un bloque y tamaños inválidos.
  - `SequenceFileTests`: ida y vuelta exacta, grabación sin fotogramas, el fichero cortado en cada uno de los bytes del
    último fotograma, cabecera cortada, fichero ajeno, fotograma dañado con su número, y una imagen lisa que comprimida
    ocupa menos de 1 KB.
  - `RecordingCommandTests`: duraciones con y sin unidad, nombres válidos y no válidos (espacios, tildes, `../`, más de
    40), límites de 10 s y 12 h.
  - `RecorderTests`, con el reloj simulado y la cámara a 15 fotogramas por segundo: un fotograma por segundo durante
    todo su tiempo, una sola a la vez, `parar`, fin sin fotogramas ni fichero, sin espacio al empezar y a mitad,
    espacio desconocido, hueco de la cámara sin recuperar lo perdido, escritura que falla, fichero cortado y líneas del
    registro.
  - `BotRunnerTests`: empezar, terminar sola avisada por el reloj, `parar` dos veces, y uso, error y falta de grabador.
    Además, textos (`BotTextsTests`) y el margen a 5,3 %/h (`PowerWatchTests`).
  - `dotnet build` de la solución con 0 avisos (app incluida); `dotnet test` 318 tests, cinco pasadas seguidas.
- Paso 1.2 en el OPPO (`verificacion/2026-11-04-fase3-paso1-grabacion.md`): el autor mandó `/grabar 1 prueba-1`;
  `record: finished prueba-1: 60 frames, 1489025 bytes, completed` y la vigilancia siguió con `frames=30 failed=0`.
  El script la trajo con la misma huella que en el móvil y la borró de allí. Leída con `SequenceReader`: 60
  fotogramas enteros, uno por segundo (de 0,89 a 1,12 s), 14,3 KB de imagen gris y 9,9 KB de JPEG por fotograma:
  **89 MB por hora**, unos 1,1 GB por noche de 12 h. CPU de la app: 21-23 % de un núcleo con la versión anterior,
  17-24 % con la nueva sin grabar y 26-27 % grabando; la cámara del sistema no cambia.
- Paso 2: 32 tests nuevos (`SequenceLabelsTests`: orden y comentarios, sin nadie, minutos y horas, retorno de carro
  de Windows, cada error con su línea, los extremos de un tramo, ida y vuelta de las horas; `SequenceSummaryTests`:
  fotos, duración, hueco, fichero cortado y huella). Con la grabación real `prueba-1`: `info` saca su fila y `hoja` su
  página, entera (60 fotos) y de un rato (`--desde 00:20 --hasta 00:29`, 10 fotos); los errores de uso dan un mensaje
  claro. El JavaScript de la página pasa `node --check`. El autor abrió la página en su navegador: fotos derechas,
  marcar, quitar y COPIAR bien. Al etiquetar `persona-cruza` tocó foto a foto y dejó fuera dos fotos en las que se le
  veía; la hoja pasó a marcar una foto por toque. Con un DOM simulado y sus etiquetas: tocar 00:21 y 00:22 junta
  `00:19-00:20` y `00:23-00:24` en `00:19-00:24`; desmarcar una foto parte el tramo; Mayúsculas marca todo el rato; y
  una hoja de un rato o de una foto cada 10 s conserva lo que no enseña. Las
  páginas no se miraron desde aquí: llevan las fotos de la casa. `dotnet build` de la solución con 0 avisos;
  `dotnet test` 350 tests, cinco pasadas seguidas. ACLARAR (2026-11-07): con un DOM simulado pasa por ×3, ×6 y normal.
- Paso 3.1: 23 tests nuevos en `MotionDetectorTests`, con fotos inventadas (una pared con grano y un cuadrado oscuro
  del 2 % de la imagen): el grano no es movimiento; el cuadrado que se mueve lo es a la segunda foto, o a la primera
  si se pide; un cambio que se para reinicia la cuenta; menos del área mínima no cuenta; la habitación 40 niveles más
  clara no es movimiento y el cuadrado se sigue viendo mientras se aclara; una foto que cambia entera es luz y
  reinicia la cuenta; lo que pasa en una zona ignorada no se ve, y la parte vigilada cuenta sobre su propia área;
  contra la foto anterior una persona quieta desaparece y contra el fondo se sigue viendo hasta que el fondo la
  absorbe; tras la luz el fondo se aprende de nuevo; `Reset`; sin encoger; valores fuera de rango; la rejilla de la
  máscara sobre cualquier tamaño. Con los valores de partida sobre las ocho grabaciones (solo números, un carácter por
  segundo): `vacia-1` nada; movimiento en todas las pasadas de día, empezando 2-3 s antes por la sombra; movimiento
  falso en `cortina` y en los encendidos de `luz-techo`; casi nada en `persona-poca-luz`. `dotnet test` 373 tests.
- Paso 3.2: 13 tests nuevos en `MotionJudgeTests` (películas inventadas de una foto por segundo con un cuadrado que
  cruza): casa quieta sin nada; persona detectada al segundo de entrar; persona que no se mueve, perdida; movimiento
  sin nadie, falsa alarma; movimiento 2 s antes cuenta para el tramo y 8 s antes es falsa alarma; segunda visita
  dentro del cooldown detectada sin aviso y fuera de él con aviso nuevo; movimiento falso dentro del cooldown no
  cuenta; dos visitas seguidas no comparten movimiento (lo cazó la primera tabla real); una foto cada 2 s; hueco de la
  cámara; zona ignorada. `dotnet test` 386 tests.

  Primera tabla (`juzgar` con los valores de partida, cooldown 2 min y adelanto 5 s; 8 grabaciones, 8 min):

  | Grabación | Con persona | Detectadas | Perdidas | Falsas alarmas | Primer movimiento (s desde que se le ve) |
  |---|---|---|---|---|---|
  | vacia-1 | 0 | 0 | 0 | 0 | |
  | persona-cruza | 3 | 3 | 0 | 0 | −1, 0, −3 |
  | persona-quieta | 1 | 1 | 0 | 0 | −1 |
  | persona-lenta | 1 | 1 | 0 | 1 | −4 |
  | persona-hacia | 1 | 1 | 0 | 0 | −2 |
  | cortina | 0 | 0 | 0 | 1 | |
  | luz-techo | 0 | 0 | 0 | 1 | |
  | persona-poca-luz | 7 | 0 | 7 | 0 | todas perdidas |
  | **Total** | 13 | 6 | 7 | 3 (22,5 por hora) | |

## Revisión del código (2026-12-27)

Primero los importantes, antes de llevar el modelo al móvil. Los marcados con (S) se vieron en una simulación en el PC;
los demás salen de leer el código y no se han reproducido en el móvil.

Importantes:
- [x] (S) Con la cámara muda, el bot decía "Sigo vivo. Vigilando desde hace…". Ahora avisa a los 5 min sin fotos y al
  volver, y el latido y `/estado` lo dicen (2026-12-27, DECISIONS 030).
- [x] `CameraCapturer` se cierra y se reabre si pasa 30 s abierta o abriéndose sin dar fotos, y reintenta si no aparece la
  cámara trasera (2026-12-27).
- [x] `WatchService`: un fallo del bot ya no tumba la vigilancia; el vigilante se programa lo primero y lo reintenta
  (2026-12-27).
- [x] `WatchService`: sin permiso de cámara ya no se pide el servicio a Android; el vigilante lo apunta y sigue probando
  (2026-12-27).

Medianos:
- [x] (S) Un `/foto` que no logra enviarse se reintenta sin fin y bloquea los comandos que van detrás. Ahora son 3
  intentos, un aviso al dueño y a por el siguiente (2026-12-28, DECISIONS 031).
- [x] Si falla una foto grande, `_still` no se limpia y las siguientes salen pequeñas hasta que se reabra la cámara.
  Ahora se da por perdida cuando la cámara dice que falló, o a los 4 s (2026-12-28).
- [x] (S) `MotionJudge`: una visita se da por detectada con el movimiento de la siguiente si empieza menos de 3 s después.
  Ahora el margen de cola acaba donde empieza la siguiente; la primera tabla sale igual (2026-12-28).

Pequeños:
- [x] (S) `juzgar` ignora las opciones mal escritas y se rompe con una grabación dañada. Ahora todos los comandos rechazan lo que
  no conocen, y las dañadas se nombran fuera de la tabla (2026-12-29).
- [x] (S) `Outbox`: con la cola llena, encolar mientras se envía el primero pierde otro mensaje. Ya no (2026-12-29).
- [x] `WatchPage` lee todo el registro para enseñar 8 líneas y no se da de baja de `RunningChanged`. Ahora lee solo
  el final y escucha solo mientras está en pantalla (2026-12-29).
- [x] (S) Un comando de hace horas se obedece al volver la red. Ahora `/desarmar`, `/probar` y `/grabar` con más de 10 min de
  retraso no se cumplen y el bot lo dice; `/armar` sí (2026-12-29, DECISIONS 038).

## Por ver de las fases cerradas

- ColorOS enciende solo el ahorro de batería al bajar del 30 % (pasó la noche del 28; la vigilancia aguantó). El ahorro está
  apagado; el encendido automático seguía puesto el 2026-12-29 y por `adb` no se puede quitar: lo cambia el autor en Ajustes.
- Android se reinició por dentro, sin apagar el móvil, el 2026-12-28 a las 18:13 UTC. La vigilancia volvió sola: hueco de 4 min
  47 s. No fue la app: el sistema se bloqueó durante su propia optimización de aplicaciones, que hace cuando el móvil está
  cargando y quieto. Sospechas sin comprobar: las tres instalaciones de ese día y el almacenamiento al 90 %. Mirar si se repite.
- La exclusión de batería se pierde al reiniciar y también al desenchufar (2026-11-03, 1 min después). La vigilancia
  aguanta sin ella y el bot avisa; si vuelve a pasar enchufado, buscar qué ajuste de ColorOS la quita.
  Pista (2026-12-28): al poner "Ejecutar en segundo plano" en ColorOS se concede también la exclusión.
- A batería y de noche, ColorOS dejó el móvil 5 h 15 min sin red (2026-11-04). En un corte de luz real el router
  también se apaga, pero si se desenchufa el móvil con el router encendido conviene saber qué ajuste lo provoca.
