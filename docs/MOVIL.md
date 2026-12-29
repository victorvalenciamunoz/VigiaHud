# El móvil: ajustes para que la vigilancia sobreviva

Validado en un OPPO A5 2020 con Android 10 y ColorOS 7.1 (`DECISIONS.md` 003). Los nombres de los menús son los de
ese móvil; en otras versiones de ColorOS cambian de sitio, pero existen los mismos interruptores.

ColorOS mata procesos en segundo plano con más agresividad que Android. No hay nada que la app pueda hacer desde el
código contra eso: hay que concederle estos permisos a mano, una vez, y comprobarlos si alguna vez deja de llegar el
latido.

## 1. Optimización de batería: excluir la app

Es el único ajuste que la app puede pedir ella misma. En la pantalla principal, panel **MÓVIL**: si pone
"Optimización de batería: activa" en rojo, pulsa **EXCLUIR DE BATERÍA** y acepta el diálogo de Android
("¿Permitir que VigíaHud ignore la optimización de batería?" > **Permitir**). El panel pasa a verde.

Qué hace: con la app excluida, Android respeta su wake lock también en modo reposo (Doze) y no la cuenta entre las
apps "inactivas". Sin esto, el servicio puede quedarse sin CPU durante los periodos de reposo.

Comprobación desde el PC: `adb shell dumpsys deviceidle whitelist | grep vigiahud`.

**Se pierde al reiniciar el móvil** (visto el 2026-10-24: tras apagarse por batería y volver a encender, la
exclusión había desaparecido). Después de cualquier reinicio, abre la app y, si el panel MÓVIL está en rojo, vuelve a
pulsar EXCLUIR DE BATERÍA. La vigilancia sobrevive sin ella si están los ajustes de ColorOS del punto 2, pero con
ella es más robusta.
En el registro, al arrancar el servicio: `info battery optimization ignored=yes`.

## 2. Ajustes de la app en ColorOS

Pulsa **AJUSTES DE LA APP** (abre "Información de la aplicación" de VigíaHud) y revisa:

![Uso de la batería: Ejecutar en segundo plano](verificacion/2026-10-23-fase1-paso5-coloros-segundo-plano.png)

| Ajuste | Dónde | Valor |
|---|---|---|
| Ejecutar en segundo plano | Ficha de la app > **Uso de la batería** | **Ejecutar en segundo plano** (no "Ejecución inteligente", que es la de fábrica y la que mató el servicio al desenchufar) |
| Inicio automático | App **Gestor del teléfono** (de OPPO) > **Permisos de privacidad** > **Aplicaciones de inicio automático** > VigíaHud. No está en Ajustes ni la app puede abrirlo (pide un permiso propio de OPPO). | Activado |

![Gestor del teléfono > Permisos de privacidad](verificacion/2026-10-23-fase1-paso5-coloros-inicio-automatico.png)
| Notificaciones | Ficha de la app > Notificaciones | Permitidas (la notificación permanente es lo que mantiene vivo el servicio) |
| Cámara | Ficha de la app > Permisos | Permitida |

Y en **Ajustes > Batería**: desactiva el Modo Ahorro de Batería **y su encendido automático al bajar de cierto nivel** (30 % de
fábrica; por `adb` se ve en `settings get system power_save_open_level_switch`, pero no se deja cambiar), y cualquier "optimización inteligente" o "modo de
reposo" que afecte a VigíaHud.

## 3. Candado en recientes

Abre el conmutador de apps recientes, localiza VigíaHud y bloquéala (candado, o deslizar hacia abajo sobre la
tarjeta y tocar el candado). Así "limpiar todo" no la cierra.

## 4. Pantalla y bloqueo

- La pantalla se apaga sola (30 s por defecto): es lo que queremos. El servicio sigue con la pantalla apagada.
- No hace falta desbloquear el móvil para que vigile. Solo para abrir la app.
- **Sin PIN ni patrón** (bloqueo por deslizamiento o ninguno). Con bloqueo seguro, Android no arranca la app tras un
  reinicio hasta que alguien desbloquee, y un corte de luz largo dejaría la vigilancia muerta hasta la próxima
  visita (`DECISIONS.md` 011). Es un móvil dedicado dentro de casa: no guarda nada más.
- Durante el desarrollo, para poder hacer capturas desde el PC, conviene activar
  Opciones de desarrollador > "Pantalla siempre activa" y quitarlo después.

## 5. USB y adb (solo para desarrollo)

Al conectar el cable, ColorOS vuelve al modo **MIDI** y `adb` no ve el móvil. En la notificación de USB elige
"Transferencia de archivos", o fija en Opciones de desarrollador > "Configuración de USB predeterminada" >
"Transferencia de archivos" para no repetirlo. `adb` está en
`C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe`.

Lecturas útiles con la app en Debug:

```
adb shell run-as com.vigiahud.app cat files/logs/vigia.log
adb shell run-as com.vigiahud.app ls files/snapshots
adb shell dumpsys activity services com.vigiahud.app
adb shell dumpsys power | grep VigiaHud
```

## 6. Instalar una versión nueva sin perder los datos

En Debug, `dotnet build src/VigiaHud.App -t:Install` conserva los datos. **En Release, no: desinstala antes la app** y borra
el registro, los secretos del bot, el modelo, los permisos y los ajustes de ColorOS (pasó el 2026-12-28). La vigilancia
gasta menos en Release, así que para dejarla puesta:

```
dotnet build src/VigiaHud.App -c Release -p:RuntimeIdentifier=android-arm64 -p:AndroidIncludeDebugSymbols=true
adb install -r src/VigiaHud.App/bin/Release/net10.0-android/android-arm64/com.vigiahud.app-Signed.apk
```

`AndroidIncludeDebugSymbols` deja leer el registro por `adb`; no se usa en un APK para publicar. El modelo de personas va
aparte, en `files/models/yolox_nano.onnx` (desde PowerShell, o Git Bash cambia las rutas):

```
adb push yolox_nano.onnx /data/local/tmp/
adb shell "chmod 644 /data/local/tmp/yolox_nano.onnx; run-as com.vigiahud.app mkdir -p files/models; run-as com.vigiahud.app cp /data/local/tmp/yolox_nano.onnx files/models/; rm /data/local/tmp/yolox_nano.onnx"
```

## 7. Medir sin cable

Con el cable puesto el móvil se carga y no se puede medir la batería. Con el móvil conectado por USB y en la misma wifi que
el PC, `adb tcpip 5555` y después `adb connect <ip del móvil>:5555`; ya se puede desenchufar. Dura hasta que el móvil se
reinicie. Mientras está activo, cualquiera en esa wifi puede pedir conectarse: `adb usb` lo apaga al acabar.

Antes de medir, mirar que el Modo Ahorro de Batería esté apagado (`adb shell settings get global low_power` da `0`). ColorOS
lo enciende solo al 30 %, y con él puesto no deja poner el candado de la app.

## Plan B si el juez de 24 h falla

Si con todo lo anterior el registro muestra huecos mayores de un minuto, la alternativa documentada en `PLAN.md` es
mantener la pantalla encendida en negro con brillo mínimo (`FLAG_KEEP_SCREEN_ON` con una actividad negra). Solo se
construirá si hace falta: consume más y gasta la pantalla.
