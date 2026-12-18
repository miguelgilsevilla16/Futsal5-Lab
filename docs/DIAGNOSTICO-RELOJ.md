# Diagnóstico del reloj (Pilaristas) — historial

Notas de la rama `desarrollo` del proyecto de trabajo, incorporadas al unificar ramas. Describen los experimentos aceptados y rechazados; el estado vigente está en `docs/CHANGELOG.md`.


## Reloj: desfases a mitad de parte (Pilaristas, 1.ª parte) — anotado 15/12/2026
- Tras corregir el inicio, a mitad de parte vuelve a descuadrar: en pantalla 16:50 la app muestra 16:49 (1 s); parado en 16:43 la app muestra 16:41 (2 s).
- Muestra: `docs/muestras/pilaristas-min16.mp4` (recorte del usuario, no versionado). Zona del reloj en su equipo: 1000,256 161x48 → ajustada a 42x12 px (1910x1080).
- Hipótesis: cambios tenues de un solo trazo (9→8, 6→5) perdidos al final de un tramo o reanudaciones; la lectura de cifras (anclaje) no corrige porque la correlación es baja (~0,39). Probar plantillas de la cifra de las unidades aprendidas del propio partido.
- Propuesta del usuario: mejorar la imagen solo de la zona del reloj antes de leerla. Plan: la app prueba varios filtros sobre el recorte y se queda con el que da más cambios a 1 s exacto y mejor lectura de cifras (como ya hace con el ancho de la zona):
  1. Canal de color con más contraste cifra/fondo (cifras blancas sobre azul: rojo o verde, no la suma RGB).
  2. Recorte de brillos y curva de contraste ajustada a la zona (cifras LED saturadas).
  3. Media o mediana de 3–5 fotogramas seguidos dentro del mismo segundo: quita el ruido de compresión sin mover el instante del cambio.
  4. Ampliación con nitidez (unsharp) para cifras de pocos píxeles.

### Diagnóstico medido (15/12/2026, corregido con fotogramas por PTS exacto)
- Lectura de pantalla: 17:07 parado de 11 a 36 s (la app coincide); 16:50 de 69 a 125 s (coincide); 16:49 hasta ~126,9 s.
- Causa real: el cambio 16:49→16:48 ocurre hacia 127,0 s. La app tiene el tick de 16:49 en 125,96 s y el siguiente en 128,66 s. Ese hueco de 2,7 s se interpreta como parada (126,46–128,16 s) y el cambio de ~127 s se pierde. A partir de ahí la app va 1 s por detrás (16:44 hasta 132,66 s, cuando la pantalla ya muestra 16:43).
- El cambio 16:44→16:43 sí es real y está en 132,63–132,68 s: el pico de 132,66 s es correcto. Una lectura previa a 10 fps situó el cambio en 133,0 s; ese error venía del muestreo, no de la imagen.
- Amplitud del cambio 16:44→16:43 ~ 6,7 en la zona de unidades frente a 35–44 en otros cambios; hay que tenerlo en cuenta al bajar el umbral.
- Lo probado y descartado (no se conserva en código):
  - Fusión de picos a 330 ms y a 250 ms: no ayuda al caso de 127 s y pierde ticks.
  - Acotar el ruido del par con la mediana del clip: sube a 172 ticks (falsos positivos) y cambia todas las paradas.
  - Mediana temporal de 3 fotogramas: sin cambios en los ticks.
- Paquete externo `ClockPersistence.cs` (persistencia por canal): solo busca en huecos de 1,75–2,25 s y no cubre el hueco de 2,7 s. Reconstrucción de ROI distinta (48×18 en 1090,270): 121 ticks de línea base frente a 139 en la app. Pendiente de validar en la app.
- Siguiente paso propuesto: revisar huecos de 2,0–3,0 s que empiecen en un tick y buscar un cambio de cifra con fotogramas exactos por PTS. Validar con `partido-largo.mp4` (98 paradas, 1200 ticks, inicio en 100883 ms) antes de aceptar cambios en el detector.

## Por hacer

### Reloj (Pilaristas, mitad de parte)
- Corrección de fase única: un solo grid de cambios por tramo, elegido por evidencia, y validación en `partido-largo.mp4` (98 paradas, 1200 ticks, inicio en 100883 ms) antes de tocar el detector. Motivo: el relleno de huecos inserta ticks en x.0 mientras la app los tiene en x.66, y el error cambia de signo (−1 s a +1 s). Estimación: ~2 h, con riesgo de no cerrarlo.
- Paquete `ClockPersistence.cs` (persistencia por canal, diagnóstico): no integrado. Solo sirve como herramienta de revisión, y busca en huecos de 1,75–2,25 s, que no es el caso de Pilaristas.

### Marcadores de otros tipos
- Dehesa Villalba (1274×720): lectura correcta en los tramos 0–3 s y 15–18 s, con zona 107×32. Pendiente de una comprobación fotograma a fotograma de la parada 3–15 s.
- Clip del 12/12 (1920×1080, 30 s): lectura de 18 ticks con zona 120×48, que incluye nombres de equipos. Pendiente de comprobar a qué fotograma corresponde cada tick.
- `prueba.mp4` (1274×720): lectura correcta con la zona automática 107×32 en (100,277), 23 ticks en 101–112 s.
- Mejora de imagen por tipo de marcador: no hace falta con los cuatro clips actuales. Queda como plan B si aparece un marcador en el que falle la lectura.

### Varios
- Icono del botón «Marcador…» (`MainWindow.axaml`): hoy es solo texto. Confirmar si se quería un icono.
- Avisos de licencia MIT de `ClockReader` y `TenthsDetector`: falta el autor y el año de copyright.
- Instalador firmado de Windows: sin decidir.
- Modelo propio e inventario, pasos 3–7 (~23–32 h, requiere decidir la licencia antes).
- Pendientes de antes: detección de la segunda parte con vídeo real, propuestas de gol y falta desde el marcador, listas de reproducción y exportación de clips, informe en PDF, estadísticas de temporada.
- Tests en este entorno: ejecutar con `ALSOFT_DRIVERS=null`; sin esa variable el host se cae por audio.

## Estado frente al plan (revisión del 15/12/2026)

Comprobado en el código de `desarrollo` (búsqueda de módulos, paquetes y funciones, sin ejecutar la app). Sección 7 de `docs/01-ANALISIS-Y-PLAN.md`.

### Fase 3 — Interfaz Avalonia
- Hecho: bienvenida y gestor de proyectos (`ProjectsView`), editores de dashboard y equipo (`DashboardsView`, `TeamsView`), vista de análisis con línea de tiempo (`MainWindow`, `TimelineControl`), búsqueda (`SearchViewModel`), estadísticas (`StatisticsView`), preferencias (botón y panel en `MainWindow.axaml`), zoom de la línea de tiempo con Ctrl+rueda.
- Parcial: atajos de teclado (hay manejo en la línea de tiempo y en la búsqueda; falta un inventario completo). Idiomas: existe `locale/es/LC_MESSAGES/longomatch.mo` y NGettext está conectado, pero las cadenas de la interfaz no pasan por `_()` (el recuento da 0), así que la traducción casi no se aplica.
- Parcial: herramienta de dibujo. `PitchControl` dibuja la pista, pero no hay dibujo sobre el vídeo.
- Parcial: editor de eventos (hay edición en `TimelineControl` y `MainWindowViewModel`; no revisé el flujo completo).
- No empezado: listas de reproducción en la interfaz (el modelo `Playlist` está en `LongoMatch.Core`, sin UI en la app).

### Fase 4 — Funciones avanzadas
- Parcial: exportación a Excel (`ClosedXML`, solo en `StatisticsViewModel`). Faltan las hojas de línea de tiempo, equipo y jugadores.
- Parcial: botones enlazados. El modelo `ActionLink` está en `LongoMatch.Core`; la app no lo usa todavía.
- No empezado: multicámara, reproductor desacoplable, presentaciones, dibujo avanzado (sin curvas Bézier), SportsCode XML, cámara IP en directo (RTSP), marca de agua (solo aparecen placeholders `Watermark=` en los XAML).
- No empezado: zoom del reproductor. El zoom que existe es de la línea de tiempo.

### Fase 6 — Empaquetado
- Hecho en primera versión: instalador NSIS para Windows (`installer/AnalizadorMatch.nsi`, `build.sh`, versión 0.1.0).
- Parcial: GStreamer no va incluido en el instalador. Si falta, el instalador descarga el runtime oficial (versión fijada en `GST_VER`).
- No empezado: AppImage y `.deb` para Linux, y actualizaciones con NetSparkle.

### Fase 7 — Calidad y entrega
- Hecho: pruebas automatizadas (66 pruebas `[Test]`/`[AvaloniaTest]` en `tests/AnalizadorMatch.App.Tests`) e historial de versiones (`docs/CHANGELOG.md`).
- Parcial: licencias. `docs/DEPENDENCIAS.md` tiene la tabla; falta un `THIRD-PARTY-NOTICES` en la raíz.
- No empezado: manual de usuario, informe de pruebas, revisión de seguridad y pruebas de rendimiento (partidos de 90 minutos y más de 2.000 eventos).

### Fase 1 y 2
- Cerradas según el propio plan (la nota de la fase 1 deja `FileDB` en lugar de SQLite).

## Punto 6 — resultados del diagnóstico (16/12/2026 tarde)

Estado: diagnóstico avanzado, sin corrección demostrada. El detector no se ha modificado.

- **Reproducido** con `ScanClockNative` sobre `pilaristas-min16.mp4` (recuadro detectado 999,9/256, 160,5×48): parada de 69,46 a 128,16 s; el primer tick posterior es 128,66 s. Después, 129,66, 130,66 (contraste 0) y 131,66 y 132,66.
- **Fotogramas clave cada 1 s** (GOP de 1 s, en x,946 s). En el recuadro completo, las diferencias máximas caen justo en esos fotogramas (p. ej. 125,946; 126,946; 127,946), por compresión y no por cambios de cifra. Así se confunden los cambios reales con el ruido de compresión.
- **Proyección sobre la diferencia 16:49→16:48** (fotogramas 126,1–126,8 s frente a 128,1–128,6 s), zona derecha (cols. 120–168) y unidades (126–166):
  - Saltos en fotogramas no clave: 126,68 s (+0,05), **127,65 s (+0,19)** y 128,65–128,68 s (+0,11 y +0,08).
  - Saltos en fotogramas clave: 125,95 s, 126,95 s (+0,3) y 127,95 s (+0,4).
  - El salto de 127,65 s apoya la hipótesis de 127,66 s frente a 127,0 s, pero es pequeño y no es concluyente por sí solo.
- **Limitaciones**: el recorte usado (1000–1168 × 252–304) es más ancho que la cifra; no se ha aislado la zona exacta de las unidades. No hay validación en `partido-largo.mp4`.
- **Pendiente (Fase A)**: reanalizar a frecuencia nativa solo los huecos de 1,75–3,25 s, ignorando los fotogramas clave, y validar con `partido-largo.mp4` (98 paradas, 1200 ticks, inicio en 100 883 ms) antes de tocar el detector.

## Punto 6 — fase A (16/12/2026, noche): criterio de cambio localizado

Copia de seguridad antes de empezar: rama `backup/pilaristas-20261217`, etiqueta `backup-pilaristas-20261217`
y tarball en la carpeta de salida. El detector no se ha modificado todavía.

Medición a 30 fps (fotogramas nativos de `pilaristas-min16.mp4`, recorte 164×52 px, 124–129 s):

- Los pares de fotogramas clave (124,967; 125,967; 126,967; 127,967; 128,967 s) cambian en **todo el recorte**
  (ninguna banda vertical queda quieta, quietBands = 0; pico/media ≈ 1,2–1,5). Es ruido de compresión, no una cifra.
- Los cambios reales de cifra son **localizados**: las bandas fuera del dígito quedan prácticamente quietas
  (quietBands ≥ 0,5; pico/media ≥ 4). Ejemplos: 125,933 s (amplitud 5,6, quietBands 0,75) y 128,667–128,700 s
  (amplitud 10,9, quietBands 0,88).
- Visualmente, 16:50 → 16:49 ocurre entre 125,93 y 125,97 s. El usuario confirma que el reloj reanuda en 2:05 (125 s).
- Entre 125,93 y 128,67 s no aparece ningún cambio localizado, ni en 126,9 ni en 127,9 s (los dígitos siguen en 16:49).
  La espera de 2,7 s está dentro del hueco de 1,75–3,25 s de la fase A. Un criterio de rescaneo a fotograma nativo
  con este filtro no inventa el tick que falta: lo deja como hueco real o como tick perdido, según se valide.

Criterio propuesto para la fase A (sin hacks de Pilaristas): en los huecos de 1,75–3,25 s, rescanear a 30 fps y aceptar un
cambio solo si es localizado (quietBands ≥ 0,5) y de amplitud suficiente. Lo que sea uniforme (keyframe) se descarta.
Pendiente: implementarlo en C# y validarlo en `partido-largo.mp4` (1200 cambios, 98 paradas, inicio 100883 ms) y en las
muestras `marcador-ejemplo-*`. Si no mejora, se conserva el detector original y se documenta.

Resultado de probar el criterio localizado en el hueco 125,93–128,67 s (pares de fotogramas nativos):
- Pasa el filtro (amplitud ≥ 4, quietBands ≥ 0,5, pico/media ≥ 4) también en 125,30; 125,37; 127,23; 127,57; 127,70 y 128,33 s.
  Según la lectura visual, el dígito sigue en 16:50 hasta 125,93 s y en 16:49 hasta después de 128,0 s, así que casi todos son falsos.
- Comparar fotogramas separados ±0,5 s no sirve: el ruido de compresión entre keyframes cambia todo el recorte (quietBands = 0).
- Conclusión: el criterio de amplitud y localización no basta para la fase A. Hace falta lectura de dígitos (fase B) en los huecos.
  El detector no se ha modificado.

## Punto 6 — fase B (intentos de geometría de dígitos, sin resultado)
- Varianza temporal por píxel (10 fps, 360 s): el fondo (jugadores y panel blanco) domina; los dígitos no se separan.
- Máscara de tinta dentro de la franja azul (mediana de fotogramas parados): los dígitos se tocan por el desenfoque del LED;
  no se separan por huecos de columnas.
- Por tanto no hay geometría automática fiable todavía. Opciones: caja dibujada por el usuario (recomendada) o segmentación
  por forma con plantillas aprendidas. Sin geometría no se puede leer el dígito de las unidades de segundo.

## Punto 6 — prueba: imaginar cambios de 1 s al reanudar tras una parada (rechazada)
- Regla probada: tras una parada (hueco ≥ 4 s entre ticks), si el tramo siguiente tiene 3 cambios seguidos de 1 s,
  imaginar hasta 2 cambios anteriores a 1 s exacto (sin pasar del tick previo + 700 ms).
- Pilaristas (min16): el reloj vuelve a contar en 125,66 s (confirmado por el usuario, 2:05) y para en 133,16 s
  (confirmado: 2:12/13). La regla da exactamente esas paradas.
- Efecto colateral: añade 4 ticks falsos en el fixture de `TestDecimas.ScanAndSeek` (esperado 75, sale 79) y cambia
  8 paradas de min16 (62,96; 225,73; 245,43; 259,23; 280,23; 344,53, además de 125,66).
- Decisión: revertida. Falta un criterio que separe una reanudación real de una parada real de ≥ 2 s.

## Punto 6 — error medido del detector original frente a paradas confirmadas (min16)
Lectura a ojo del usuario (±0,5 s) frente a `baseline-min16.txt`:
- Inicio de parada: entre −0,74 y +0,66 s.
- Fin de parada: entre −1,07 y +1,73 s (la de 2:05 es +1,46 s, el caso conocido).
- Suma de errores fin−inicio en 7 paradas: +1,79 s, sin sesgo sistemático claro.
Conclusión: el detector original acierta las paradas con error de ±1–2 s. Se deja tal cual; la corrección manual
de la hora de reanudación queda como posible mejora de producto (decisión del usuario).
