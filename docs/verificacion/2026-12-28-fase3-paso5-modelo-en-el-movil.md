# Fase 3 · paso 5: YOLOX-Nano en el OPPO, tiempo y CPU (2026-12-28)

OPPO A5 2020 enchufado al PC, pantalla encendida, ONNX Runtime 1.28.0. Falta la batería.

## Tiempo por foto según la configuración

Versión de prueba, sin commit: 30 fotos seguidas de la cámara por configuración. "Preparar" es girar la foto, pasarla a
color y encajarla en el tamaño del modelo; "CPU" es el tiempo de procesador que añade cada foto.

| Compilación | Motor | Preparar | Modelo | Total | CPU |
|---|---|---|---|---|---|
| Debug | 1 hilo | 153 ms | 231 ms | 384 ms | 370 ms |
| Debug | 2 hilos | 152 ms | 140 ms | 292 ms | 391 ms |
| Debug | 4 hilos | 151 ms | 142 ms | 294 ms | 553 ms |
| Debug | XNNPACK, 1 hilo | 153 ms | 195 ms | 348 ms | 340 ms |
| Debug | XNNPACK, 2 hilos | 153 ms | 148 ms | 300 ms | 383 ms |
| Debug | XNNPACK, 4 hilos | 154 ms | 171 ms | 326 ms | 548 ms |
| **Release** | **1 hilo** | 49 ms | 236 ms | **285 ms** | 274 ms |
| Release | 2 hilos | 48 ms | 142 ms | 189 ms | 292 ms |
| Release | XNNPACK, 1 hilo | 48 ms | 198 ms | 246 ms | 238 ms |

Con una foto cada 2 s en vez de seguidas, los tiempos suben entre 10 y 30 ms.

## CPU de la vigilancia (% de un núcleo, ventanas de 30 s)

| Versión | App | Cámara del sistema (proveedor) | `cameraserver` |
|---|---|---|---|
| Debug, sin modelo | 20-22 | 101-110 | 9-10 |
| Release, modelo cargado sin usarse | 17-19 | 103-113 | 9-10 |
| **Release, el modelo mira una foto cada 2 s** | **33-35** | 109-113 | 10-11 |

```
08:16:58	info	people: model ready in 245 ms
08:19:59	info	people: photos=30 skipped=0 failed=0 mean=299ms max=321ms surest=0%
08:20:59	info	people: photos=30 skipped=0 failed=0 mean=292ms max=312ms surest=0%
```

Memoria: 165 MB. Conexiones de la app en 30 s: una, con Telegram.

## Falta

- **Batería:** con el cable puesto no se puede medir. Hace falta tenerlo desenchufado unas horas.
- **Que vea a alguien en el móvil:** las fotos salían casi negras (1 KB), así que `surest=0%` no dice nada. Hace falta
  cruzar por delante con luz.

## Incidente

La primera instalación de la versión definitiva se hizo con `dotnet build -c Release -t:Install`, que **desinstala antes la
app** (en Debug no lo hace). Se perdieron el registro que quedaba en el móvil y las fotos de muestra; se repusieron el modelo,
los secretos del bot, el permiso de cámara y "Ejecutar en segundo plano". Cómo instalar sin perder nada, en `MOVIL.md`.
Al reponer "Ejecutar en segundo plano" en ColorOS, la app quedó también excluida de la optimización de batería, sin tocar su
botón: los dos ajustes van unidos en este móvil.
