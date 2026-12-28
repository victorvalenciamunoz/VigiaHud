# Grabaciones de prueba

Las escenas con las que se ajusta y se juzga la detección (fase 3, DECISIONS 024, 025 y 037). Son el interior
de una casa: **las grabaciones no entran nunca en el repo**. Viven en `%USERPROFILE%\.vigiahud\secuencias\`, cada una
con su fichero de etiquetas al lado. Aquí solo va la lista, con la huella de cada fichero para saber sobre qué
grabaciones exactas se hizo cada tabla.

## Cómo se graba y se etiqueta

1. Desde Telegram: `/grabar 2 nombre` (2 minutos) o `/grabar 12h nombre`. Nombres neutros: qué pasa, nunca dónde.
2. En el PC, con el móvil por USB: `powershell -File scripts\pull-recordings.ps1`.
3. `dotnet run --project src/VigiaHud.Console -- hoja nombre` y abrir la página que dice, en el navegador.
4. Tocar cada foto en la que se vea a alguien (con Mayúsculas se marcan todas desde el toque anterior), COPIAR, y
   pegarlo en el `.txt` con el mismo nombre que la grabación (lo dice la página). **Cuenta como persona cualquier parte
   del cuerpo**, aunque sea a medias, tras una puerta o movida. Si no sale nadie, el fichero lleva solo un comentario:
   así cuenta como "sin nadie". Sin `.txt`, la grabación está sin etiquetar y el juez no la usa.
5. `dotnet run --project src/VigiaHud.Console -- info` y copiar aquí la tabla.

## Lote 1 (ajuste, en casa del autor)

Completo. Con él se eligieron el modelo y los valores del movimiento. Un minuto cada una. En las escenas sin
persona hay que quedarse fuera de la imagen (si se sale, se etiqueta).

| Nombre | Qué se hace |
|---|---|
| `vacia-1` | La habitación sin nadie. |
| `persona-cruza` | Cruzar la habitación de lado a lado, a paso normal. Dos o tres veces. |
| `persona-quieta` | Entrar, quedarse quieto unos 30 s y salir. |
| `persona-lenta` | Cruzar muy despacio. |
| `persona-hacia` | Acercarse de frente a la cámara y alejarse. |
| `persona-poca-luz` | Cruzar con solo una lámpara o una luz débil. |
| `luz-techo` | Sin nadie a la vista: encender y apagar la luz del techo varias veces. |
| `cortina` | Sin nadie a la vista: una cortina o persiana que se mueve (ventana abierta o a mano desde fuera de la imagen). |

## Lote del juez (otros sitios)

Dos o tres grabaciones de 2 o 3 minutos, en otras habitaciones o en la segunda residencia, con luz: `sitio-1`, `sitio-2`…
Se graban y se etiquetan sin cambiar antes ningún valor. En cada una:

- cruzar cerca de la cámara y cruzar por el fondo, lo más lejos posible;
- sentarse o quedarse quieto un rato;
- dejar un trozo sin nadie.

Si en alguna entra el sol y mueve sombras, mejor.

## Lista

| Grabación | Inicio (UTC) | Duración | Fotos | Etiquetas | Tamaño | SHA-256 |
|---|---|---|---|---|---|---|
| 20261104-113953Z-vacia-1 | 2026-11-04 11:39 | 01:00 | 60 | sin nadie | 1,2 MB | `eaeb864b40830517195ac444de5f88ab19de1f6f3d3ed8118830c91fb6e4dea4` |
| 20261104-114122Z-persona-cruza | 2026-11-04 11:41 | 00:59 | 60 | 00:06-00:07, 00:11-00:12, 00:19-00:24 | 1,2 MB | `2c07731535da3a75d7d7825e02043c839a413ace5eeeb514cac1343a707e5ef9` |
| 20261104-123852Z-persona-quieta | 2026-11-04 12:38 | 01:00 | 60 | 00:06-00:20 | 1,5 MB | `533f1bfa3815622c689117c707c0ecb9274a86886e67cb52df5376bf2778fd81` |
| 20261104-124240Z-persona-lenta | 2026-11-04 12:42 | 01:00 | 60 | 00:12-00:19 | 1,5 MB | `b0067cb94dbc18b253d7b4de5ff42a128b4aec100db8ef5680d8aecdac846cb3` |
| 20261104-124438Z-persona-hacia | 2026-11-04 12:44 | 01:00 | 60 | 00:08-00:18 | 1,5 MB | `bf85d7b8d263f7f83bd94dffaa1246c15363c61fc0d086e0e686a59d9dbc867a` |
| 20261104-131846Z-cortina | 2026-11-04 13:18 | 01:00 | 60 | sin nadie | 0,9 MB | `6c7f3c6c7cc5df53b0424e6425691b693636884f20a9ca3e1e6c6d911affce52` |
| 20261107-100012Z-luz-techo | 2026-11-07 10:00 | 00:59 | 60 | sin nadie | 1,0 MB | `54b6364d8f4f1e35be1a1b0b2cf296c454c84cc12bdfffa0dcac0f3db6fd216b` |
| 20261107-101750Z-persona-poca-luz | 2026-11-07 10:17 | 01:00 | 60 | 00:15-00:15, 00:23-00:23, 00:35-00:36, 00:42-00:43, 00:51-00:51, 00:54-00:54, 00:58-00:59 | 0,5 MB | `ae745387e4d0fa7da18b2964617e637e135f429ffa43c313a7e8dc3388948659` |
