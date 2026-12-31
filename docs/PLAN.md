# Plan

**Fase actual: 3** (las fases 1 y 2 se cerraron el 2026-11-03 y el 2026-11-04; su historia está en `docs/historia.md`)

---

## Fase 1 — Que sobreviva

Objetivo: un servicio en primer plano que hace una foto cada N segundos con la pantalla apagada
y sigue vivo durante al menos 24 h seguidas.

- Antes de nada: preguntar al usuario modelo y versión de Android del móvil que va a usar,
  y fijar con eso la versión mínima soportada (DECISIONS.md).
- App MAUI Android mínima: pantalla con botón Iniciar/Parar vigilancia y estado.
- Foreground service de tipo cámara, con notificación permanente. Se inicia con la app visible.
- Captura periódica (p. ej. cada 2 s) a baja resolución; guardar solo cada X minutos para depurar.
- Registro persistente: arranques, paradas, errores, número de capturas, batería y temperatura cada 10 min.
- Guiar al usuario para excluir la app de la optimización de batería.
- Plan B documentado si el servicio con pantalla apagada falla en ese móvil: pantalla encendida en negro
  con brillo mínimo (wake lock / keep screen on).
- Arranque automático tras reinicio del móvil: investigar qué permite Android para este caso y documentarlo.

**Juez:** dejarlo 24 h con la pantalla apagada y enchufado. El registro debe mostrar capturas continuas
sin huecos mayores de 1 minuto. Repetir 72 h antes de dar la fase por cerrada. Resultados en STATUS.md.

## Fase 2 — Telegram

- Bot con long polling (`getUpdates`); sin webhooks.
- Solo responde al chat ID autorizado; el resto se ignora y se registra.
- Comandos: `/foto`, `/estado`, `/ayuda`.
- Latido diario a una hora fija ("sigo vivo" + resumen: uptime, batería, temperatura, avisos del día).
- Aviso de cargador desconectado / reconectado.
- Reconexión automática si cae el wifi o Telegram no responde (con backoff), registrando cada corte.

**Juez:** cortar el wifi del router 10 minutos y comprobar que vuelve solo y avisa del corte.

## Fase 3 — Detectar personas

Une las antiguas fases 3 (movimiento) y 4 (personas); la 5 conserva su número (DECISIONS 028).

Objetivo: saber si hay alguien, en cualquier habitación, sin ajustar nada al cambiar el móvil de sitio.

- El movimiento solo despierta: valores fijos y sensibles, iguales en todas partes. Sin máscaras.
- Un modelo de detección de personas ya entrenado, en el propio móvil, decide. Valorar opciones (licencia, tamaño,
  mantenimiento, velocidad en un móvil viejo), documentarlo y que elija el autor.
- Probar el modelo primero en el PC, con las grabaciones que ya hay, y medir después su tiempo y su consumo en el OPPO,
  antes de construir nada encima.
- Cooldown para no mandar 50 avisos seguidos.
- Solo se avisa si el modelo confirma persona. Un aviso por visita (DECISIONS 034).
- `/armar`, `/desarmar` (estado persistente: sobrevive a reinicios). Adelantado de la fase 5 (DECISIONS 035).
- Comprobación al colocar el móvil: se pide por Telegram, se cruza la habitación y el bot contesta con la foto y si ha
  visto a alguien. No ajusta nada: dice si ese sitio vale.
- Consola: pasar la detección sobre secuencias grabadas y sacar métricas.

**Juez** (DECISIONS 039), con el móvil en su sitio y con luz: tres `/probar` cruzando cerca (le ve en los tres) y tres por el
fondo o sentándose (le ve al menos en dos). Después, 7 días en casa del autor, con vida normal, y un aviso falso como mucho: el que
llega con una foto sin nadie. Resultados en STATUS.md. Las grabaciones etiquetadas sirvieron para elegir el modelo y los valores, y quedan para comparar cambios.

## Fase 5 — Ráfagas y detalles

- Al detectar: ráfaga de 3-5 fotos o clip corto.
- Rotación de imágenes guardadas en el móvil (límite de espacio).
- Comportamiento nocturno: decidir qué hacer con poca luz (umbral distinto, avisar de baja visibilidad…).
- Guardar unos segundos alrededor de cada detección, para traer las falsas alarmas reales al PC y añadirlas a las
  pruebas (idea de la fase 3, DECISIONS 024).
