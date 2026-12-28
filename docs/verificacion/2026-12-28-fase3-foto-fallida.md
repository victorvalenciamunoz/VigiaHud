# Fase 3 · una foto grande que falla no estropea las siguientes, en el OPPO (2026-12-28)

La cámara no falla a voluntad, así que se hizo con una versión de prueba, sin commit, que al arrancar pedía fotos por el
mismo camino que `/foto`: una normal, una que nunca se manda a la cámara, dos normales, una cancelada a la cámara y
otras normales. Horas en UTC.

```
07:02:06	info	TEST: mode='' got 22 KB in 900 ms
07:02:07	info	TEST: capture never sent
07:02:11	error	photo capture failed: no photo from the camera in 4 s
07:02:11	info	TEST: mode='mute' got 1 KB in 4296 ms
07:02:14	info	TEST: mode='' got 22 KB in 824 ms
07:02:16	info	TEST: mode='' got 22 KB in 862 ms
07:02:18	info	TEST: captures aborted
07:02:18	error	photo capture failed: camera failure Flushed
07:02:18	info	TEST: mode='abort' got 1 KB in 394 ms
07:02:20	info	TEST: mode='' got 20 KB in 768 ms
```

- La foto que falla se sustituye por una de la vigilancia (1 KB, a oscuras) y la siguiente ya sale grande. Antes, todas las
  posteriores salían pequeñas hasta reabrir la cámara.
- Cancelar para también la cámara (así funciona Android): se recuperó sola a los 31 s (DECISIONS 030) y las fotos grandes
  siguieron saliendo.
- Después se instaló la versión buena.

## Sin probar

- Una foto que llegue tarde, después de darla por perdida, justo cuando se ha pedido otra: contestaría a la nueva con una
  imagen de unos segundos antes.
- El aviso de "No he podido contestar" en el móvil: solo con tests, porque hace falta que Telegram conteste a unas cosas
  y a otras no.
