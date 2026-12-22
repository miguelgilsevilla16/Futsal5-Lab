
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

### Primera versión pública (evaluación del 20/12/2026) — hecho el 22/12/2026
- [x] Prueba de fps en Windows: ahora cuenta fotogramas reales (la cámara lenta alarga fotogramas; el fps declarado del MP4 varía según la versión de GStreamer).
- [x] `System.Security.Cryptography.Pkcs` fijado a 10.0.16.
- [x] PDFsharp-MigraDoc y sus dependencias en `THIRD-PARTY-NOTICES.md`.
- [x] Instalador probado en CI en un Windows sin GStreamer: instalación silenciosa, la app abre y sigue viva, desinstalación limpia. Falta una prueba en un PC físico limpio (la hace el usuario).
- [x] Versión 1.0.0 (app, instalador y notas en `docs/NOTAS-VERSION.md`). La etiqueta `v1.0.0` genera un borrador de release con el instalador; publicarlo es manual.
- [x] Crear proyecto sin congelar la ventana (vídeo analizado en segundo plano, con barra de progreso).
- [x] Ventana maximizada al abrir.
- [x] El gol cuenta como tiro a puerta (decidido por criterio habitual; se puede revertir en `StatisticsViewModel`, listas `shotNames`/`onTargetNames`).
- [x] Columnas de amarillas y rojas por jugador en Excel y PDF.
- [x] Guía rápida de una página (`docs/MANUAL.md` y `.pdf`, en el menú Inicio).
- [x] Vídeo que arrancaba solo: Intro en campos de texto y Espacio en otras pestañas. Corregido.

Encontrado en el partido de prueba del 22/12 y corregido: la tecla M no marcaba la roja; la barra de cambio hacía saltar los jugadores.

Pendiente menor:
- Los nombres por defecto de los jugadores siguen siendo «Jugador N».
- La valoración PIR no resta por tarjetas (sin peso definido).
- La lista de proyectos muestra el resultado «(0-0)» aunque el partido tenga goles.

Para la versión 2: firma del instalador, reloj de marcadores difíciles (Pilaristas, abajo) y prueba con usuarios reales.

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
- Instalador firmado de Windows: sin decidir.
- Plataforma: solo Windows x64. No hay AppImage ni `.deb`.
- Modelo propio e inventario, pasos 3–7 (~23–32 h, requiere decidir la licencia antes).
- Pendientes de antes: detección de la segunda parte con vídeo real, propuestas de gol y falta desde el marcador, listas de reproducción y exportación de clips, informe en PDF, estadísticas de temporada.
- Tests en este entorno: ejecutar con `ALSOFT_DRIVERS=null`; sin esa variable el host se cae por audio.

## Estado frente al plan (revisión del 15/12/2026)

Comprobado en el código de `desarrollo` (búsqueda de módulos, paquetes y funciones, sin ejecutar la app). Sección 7 de `docs/01-ANALISIS-Y-PLAN.md`.

### Fase 3 — Interfaz Avalonia
- Hecho: bienvenida y gestor de proyectos (`ProjectsView`), editores de dashboard y equipo (`DashboardsView`, `TeamsView`), vista de análisis con línea de tiempo (`MainWindow`, `TimelineControl`), búsqueda (`SearchViewModel`), estadísticas (`StatisticsView`), preferencias (botón y panel en `MainWindow.axaml`), zoom de la línea de tiempo con Ctrl+rueda.
- Hecho: atajos de teclado, inventario en `docs/ATAJOS.md`. Idiomas: existe `locale/es/LC_MESSAGES/longomatch.mo` y NGettext está conectado, pero las cadenas de la interfaz no pasan por `_()` (el recuento da 0), así que la traducción casi no se aplica.
- Parcial: herramienta de dibujo. `PitchControl` dibuja la pista, pero no hay dibujo sobre el vídeo.
- Parcial: editor de eventos (hay edición en `TimelineControl` y `MainWindowViewModel`; no revisé el flujo completo).
- No empezado: listas de reproducción en la interfaz (el modelo `Playlist` está en `LongoMatch.Core`, sin UI en la app).

### Fase 4 — Funciones avanzadas
- Parcial: exportación a Excel (`ClosedXML`, en `StatisticsViewModel`). Hojas actuales: Resumen, Categorías, Partes, Jugadores, Equipo, Eventos (la línea temporal está en «Eventos»), Minutos local y Quintetos local. «Equipo» es propuesta nueva pendiente de revisión.- Parcial: botones enlazados. El modelo `ActionLink` está en `LongoMatch.Core`; la app no lo usa todavía.
- No empezado: multicámara, reproductor desacoplable, presentaciones, dibujo avanzado (sin curvas Bézier), SportsCode XML, cámara IP en directo (RTSP), marca de agua (solo aparecen placeholders `Watermark=` en los XAML).
- No empezado: zoom del reproductor. El zoom que existe es de la línea de tiempo.

### Fase 6 — Empaquetado
- Hecho en primera versión: instalador NSIS para Windows (`installer/AnalizadorMatch.nsi`, `build.sh`, versión 0.1.0).
- Parcial: GStreamer no va incluido en el instalador. Si falta, el instalador descarga el runtime oficial (versión fijada en `GST_VER`).
- Fuera de alcance por ahora: AppImage y `.deb` (solo Windows x64). Actualizaciones con NetSparkle: no empezado.

### Fase 7 — Calidad y entrega
- Hecho: pruebas automatizadas e historial de versiones (`docs/CHANGELOG.md`).
  Conteo real de `dotnet test AnalizadorMatch.sln` en este entorno (sandbox Linux, comprobado el 16/12/2026):
  - `Tests/AnalizadorMatch.App.Tests`: 74 correctas, 8 omitidas (requieren GStreamer o vídeo real).
  - `Tests/AnalizadorMatch.Core.Tests`: 160 correctas, 13 omitidas.
  - `Tests/AnalizadorMatch.Multimedia.GStreamer.Tests`: 33 correctas, 1 fallida, 1 omitida. La fallida es `AudioAndVideoStayInSyncOverManyClips`, que usa GStreamer real; el fallo ocurre en el montaje de clips (`GstVideoEditor.Concat`). No se ha investigado la causa; el módulo no se ha tocado en esta fase.
  - Total: 290 pruebas en las tres suites. El entorno de Windows x64 de referencia no se ha vuelto a ejecutar tras estos cambios.
- Pruebas omitidas por `[Ignore("Not implemented")]`: 12 métodos vacíos en `Tests/AnalizadorMatch.Core.Tests/Store/TestProject.cs` (10) y `TestProjectDescription.cs` (2). Se han eliminado 7 métodos vacíos que apuntaban a API que no existe (`GetLineup`, `GetPenaltyCards`, `GetPenaltyCardEvents`, `GetScores`, `GetScoreEvents`, `GetSubstitutionEventType`, `SubstituePlayer`) y las dos clases vacías de `Drawables` (`TestCircle`, `TestCounter`). `TestConsolidateDescription` ya tiene una prueba real.
- Parcial: licencias. `docs/DEPENDENCIAS.md` tiene la tabla; falta un `THIRD-PARTY-NOTICES` en la raíz.
- No empezado: manual de usuario, informe de pruebas, revisión de seguridad y pruebas de rendimiento (partidos de 90 minutos y más de 2.000 eventos).

### Fase 1 y 2
- Cerradas según el propio plan (la nota de la fase 1 deja `FileDB` en lugar de SQLite).
