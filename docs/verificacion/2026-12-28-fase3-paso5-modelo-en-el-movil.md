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

### En su sitio: batería y gente de verdad

Misma versión, en su sitio, con luz, desenchufado, pantalla apagada, ahorro de batería apagado y leído por wifi:

| Tramo (UTC) | Batería | Fotos miradas por minuto (de 30) |
|---|---|---|
| 12:54-13:24 | 58 → 56 % | 2,0 |
| 13:24-13:54 | 56 → 53 % | 2,7 |
| 13:54-14:24 | 53 → 49 % | 12,4 |
| 14:24-14:54 | 49 → 45 % | 12,3 |
| 14:54-15:24 | 45 → 42 % | 2,4 |

- **6,4 % por hora** en total (16 puntos en 2 h 30 min), frente al 7,6 % mirando todas las fotos. **Pasa del límite de 5,8.**
- Con poco movimiento (tres tramos, 1 h 30 min), unos **5,3 %/h**; con gente en la habitación (una hora), unos 8 %/h.
- 0,36-0,37 s por foto; ninguna saltada ni fallida.
- Al cruzar el autor, `surest` marcó 82 y 87 %. En la última media hora, con la habitación vacía, casi siempre 1 %.
- En la hora movida marcó casi siempre 50-95 %. Había gente: sale alguien en las seis fotos de muestra de ese rato (una
  cada 10 min), casi siempre en una mesa al fondo, en el borde de la imagen. Las fotos no están en el repo.

**Cuánto fiarse:** la batería se lee de punto en punto, así que cada tramo de media hora baila unos 2 %/h. El contador de
carga del móvil (a saltos de 50 mAh) ve menos ahorro: unos 240 mA de media frente a 250 mirando todas; por tramos, unos 200
con poco movimiento y 300 con gente. La dirección es clara; la cifra exacta, no.

### Una noche entera a batería (28 al 29 de diciembre)

El móvil quedó desenchufado 10 h 58 min sin que nada se moviera (la cámara solo veía negro): una foto mirada por minuto y 0 % de seguridad de 21:00 a
06:59 UTC. Del 99 al 22 % en 10 h 41 min: **7,2 % por hora**, unas 14 h desde el 100 %.

| Mismo tramo de batería | Noviembre, sin modelo | Esta noche |
|---|---|---|
| 93 → 67 % | 5,2 %/h | 6,5 %/h |
| 62 → 46 % | 5,3 %/h | 6,8 %/h |

**Corrige lo de arriba:** los 5,3 %/h "con poco movimiento" salían de tres tramos de media hora y no se confirman. Aun quieto,
gasta alrededor de un 25-30 % más que en noviembre. No está medido cuánto es del modelo y cuánto de lo demás que ha
cambiado desde entonces.

La vigilancia no tuvo ni un hueco de más de 90 s esa noche, tampoco con el ahorro de batería que ColorOS enciende al 30 %.
Estuvo sin red dos veces (3 h 28 min y 2 h 9 min) y volvió sola.

## Incidente

La primera instalación de la versión definitiva se hizo con `dotnet build -c Release -t:Install`, que **desinstala antes la
app** (en Debug no lo hace). Se perdieron el registro que quedaba en el móvil y las fotos de muestra; se repusieron el modelo,
los secretos del bot, el permiso de cámara y "Ejecutar en segundo plano". Cómo instalar sin perder nada, en `MOVIL.md`.
Al reponer "Ejecutar en segundo plano" en ColorOS, la app quedó también excluida de la optimización de batería, sin tocar su
botón: los dos ajustes van unidos en este móvil.
