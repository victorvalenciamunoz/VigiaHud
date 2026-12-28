# Fase 3 · paso 5: YOLOX-Nano en el OPPO, tiempo, CPU y batería (2026-12-28)

OPPO A5 2020, ONNX Runtime 1.28.0. Tiempos y CPU con el móvil enchufado al PC y la pantalla encendida, salvo donde se dice.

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

## Batería y CPU sin cable

Versión Release, el modelo mirando una foto cada 2 s, pantalla apagada, ahorro de batería apagado, conectado por wifi.

| Hora (UTC) | Batería | Temperatura |
|---|---|---|
| 08:51 | 55 % | 28,5 °C |
| 09:21 | 52 % | 25,0 °C |
| 09:51 | 48 % | 25,1 °C |
| 10:21 | 44 % | 25,7 °C |
| 10:51 | 40 % | 25,6 °C |
| 11:21 | 36 % | 25,7 °C |

- **7,6 % por hora** (19 puntos en 2 h 30 min), unas 13 h desde el 100 %. El límite era 5,8 %/h.
- CPU en ese estado: la app 38-39 % de un núcleo, el proveedor de cámara 114-116 %, `cameraserver` 11 %.
- 0,38 s por foto de media (0,29 s enchufado con la pantalla encendida). En 150 minutos, ninguna saltada ni fallida.

**Lo que no dice:** cuánto de ese gasto es del modelo. La referencia de 5,3 %/h es de noviembre, en Debug, de noche y sin
apuntar si el ahorro de batería estaba puesto. Falta repetir la medida con esta versión sin mirar fotos.

## Ver a alguien

Al cruzar el autor por delante, con luz, `surest` marcó 95 % en ese minuto y 76 % en el siguiente.

En los 149 minutos de la medida con el móvil ya quieto, `surest` se quedó en 1-3 % en 143 y subió a 69-91 % en 6 sueltos. La app aún no
guarda la foto que lo provoca, así que el registro no dice si pasó alguien o son falsas alarmas. El autor cree
posible que pasara gente: no cuenta ni como acierto ni como falsa alarma.

## Con el movimiento delante

Versión nueva (DECISIONS 033): el modelo mira las fotos en las que algo se mueve y una por minuto. Móvil enchufado, pantalla
encendida y fotos casi negras (1 KB), como en la primera tabla de CPU. Seis ventanas de 30 s:

| | App | Proveedor de cámara | `cameraserver` |
|---|---|---|---|
| Mirando todas | 33-35 | 109-113 | 10-11 |
| **Con el movimiento delante** | **18-21** | 100-113 | 9-10 |

```
12:14:16	info	people: photos=1 quiet=29 skipped=0 failed=0 mean=291ms max=291ms surest=0%
12:15:16	info	people: photos=1 quiet=29 skipped=0 failed=0 mean=299ms max=299ms surest=0%
```

Con el objetivo tapado casi nada puede moverse: falta verlo en su sitio, con luz y con alguien cruzando, y medir la batería.

## Incidente

La primera instalación de la versión definitiva se hizo con `dotnet build -c Release -t:Install`, que **desinstala antes la
app** (en Debug no lo hace). Se perdieron el registro que quedaba en el móvil y las fotos de muestra; se repusieron el modelo,
los secretos del bot, el permiso de cámara y "Ejecutar en segundo plano". Cómo instalar sin perder nada, en `MOVIL.md`.
Al reponer "Ejecutar en segundo plano" en ColorOS, la app quedó también excluida de la optimización de batería, sin tocar su
botón: los dos ajustes van unidos en este móvil.
