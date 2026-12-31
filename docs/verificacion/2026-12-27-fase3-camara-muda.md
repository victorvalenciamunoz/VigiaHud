# Fase 3 · fallos importantes de la revisión, provocados en el OPPO (2026-12-27)

La cámara no se puede congelar desde fuera, así que las dos primeras pruebas se hicieron con una versión de prueba, sin
commit, que tiraba las fotos o callaba la respuesta de la apertura mientras existiera un fichero. La tercera y la cuarta, con
la versión buena. Horas en UTC.

## 1. La cámara deja de dar fotos (6 min)

```
19:34:40	error	camera stalled without frames for 31 s; closing it
19:34:41	info	camera 0 free again; reopening
19:34:41	info	camera ready, 15-15 fps
   (lo mismo cada 32 s mientras dura el atasco)
19:39:53	info	camera: no frames since 2026-12-27T19:34:08Z; owner told
19:40:53	info	camera: frames again after 7 min; owner told
19:41:53	capture	frames=30 failed=0 period=60s
```

El autor recibió los dos mensajes: "La cámara no da fotos desde hoy a las 20:34: ahora mismo no vigilo. Sigo intentando
abrirla y te aviso si vuelve." y "La cámara vuelve a dar fotos. Estuve 6 min sin vigilar." (el registro redondea y el
mensaje no).

## 2. La apertura no contesta, y contesta tarde

```
19:42:32	info	TEST: opening left unanswered; answering in 40 s
19:43:04	error	camera stalled while opening for 31 s; closing it
19:43:12	info	TEST: late answer
19:43:12	info	camera 0 free again; reopening
   (otra vez igual)
19:43:53	info	camera ready, 15-15 fps
19:44:54	capture	frames=30 failed=0 period=60s
```

La respuesta tardía se cierra sin tocar la apertura nueva. Como la abandonada retiene la cámara, la siguiente no entra
hasta que se suelta.

## 3. El bot no puede arrancar

Fichero de secretos ilegible (`chmod 000`) al arrancar, y arreglado después:

```
19:48:10	start	service started
19:48:10	error	telegram: bot could not start: UnauthorizedAccessException: Access to the path '…/telegram.json' is denied.
19:49:10	capture	frames=30 failed=0 period=60s
20:01:26	info	watchdog: bot not running; starting it again
20:01:27	info	telegram: bot started
```

## 4. Sin permiso de cámara

El autor lo quitó a mano en Ajustes (ColorOS no deja por `adb`). Android cerró la app, y el vigilante lo intentó después:

```
20:12:14	start	app opened v0.1.0
20:12:15	error	watchdog: could not start the service: InvalidOperationException: camera permission missing; the watch cannot start. Open the app and press INICIAR.
```

La app siguió abierta, sin cierre por error, y con la siguiente alarma programada. Con INICIAR y el permiso dado de nuevo,
la vigilancia volvió en 1 s (`20:15:48 service started`, `20:15:49 camera ready`).

## Sin probar

- Un cierre de cámara que se quede bloqueado, y que no aparezca la cámara trasera.
