# AnalizadorMatch — contexto para Claude Code

Versión avanzada e independiente de LongoMatch 1.1.1 (GPL v2+), distribuida como **AnalizadorMatch** bajo **GPL v3+**, solo **Windows x64**, sobre **.NET 10 LTS + Avalonia + SkiaSharp + GStreamer 1.x**.

Lee primero `docs/desarrollo/01-ANALISIS-Y-PLAN.md` (diagnóstico, tabla comparativa, fases) y `docs/CHANGELOG.md` (estado real).

## Reglas del proyecto (del usuario)
- Respetar licencias. **Nada** del Programa B (LongoMatch Video Analysis, propietario): ni código, ni SVG, ni plantillas, ni textos, ni copiar su interfaz. No tocar sus licencias/activación. Solo es referencia funcional.
- Código original para funciones nuevas; dependencias libres y compatibles con GPL v3 (registrar en `docs/DEPENDENCIAS.md`). EPPlus NO (comercial): usar ClosedXML.
- Sin botones sin función ni soluciones provisionales presentadas como definitivas.
- Pruebas tras cada funcionalidad; no dar nada por terminado solo porque compile.
- Commit al terminar cada fase/parte, en la rama `desarrollo`. El original intacto está en la etiqueta `original-1.1.1`.
- Preguntar al usuario solo en decisiones importantes (arquitectura, diseño, licencia, irreversibles). El usuario escribe en español.
- Sin alternativas a Longocloud ni a la app móvil (decisión del usuario).

## Estructura
- `src/LongoMatch.Core`, `src/LongoMatch.Services`, `src/LongoMatch.Drawing`: código del original portado a .NET 10.
  Se conservan los nombres `LongoMatch.*` internos a propósito: garantizan compatibilidad de ficheros `.lct/.ltt/.lgm` y BD `.ldb` en ambos sentidos con el Programa A. La interfaz no debe mostrar la marca LongoMatch.
- `src/LongoMatch.Multimedia.GStreamer`: P/Invoke propio sobre GStreamer 1.x (sin bindings de terceros). Hecho: `GstDiscoverer`, `GstFramesCapturer`, `GstPlayer`.
- `tests/*`: NUnit 3.14 + Moq. Vídeos de prueba generados al vuelo con GStreamer (sin binarios en el repo). Prueba opcional con vídeo real: variable `AM_SAMPLE_VIDEO`.
- Carpetas `LongoMatch.*` en la raíz que no están en `src/`: código original **aún no portado** (GUI GTK, Multimedia 0.10, libcesarplayer en C, Addins, Plugins, Migration). Sirven de referencia; se sustituyen, no se compilan.
- Solución: `AnalizadorMatch.sln` (no usar `LongoMatch.sln`, es la original).

## Decisiones técnicas que no hay que deshacer
- **C# 13 fijado** (`<LangVersion>13.0</LangVersion>`) en el código portado: en C# 14 `field` es palabra clave en accesores y cambia la semántica del original.
- `SafeTypeBinder` (lista blanca de `$type` en JSON) y sin BinaryFormatter: corrige RCE del original.
- `SafePaths` para cualquier nombre que acabe en ruta (plantillas, equipos, BD): corrige path traversal del original.
- Almacenamiento: se mantiene `FileDB` (formato real de 1.1.1), no SQLite.
- GStreamer: el offset de `type`/`src` en GstMessage se detecta en tiempo de ejecución (`Gst.Init`). No usar funciones `static inline` de GStreamer (p. ej. `gst_caps_unref`): usar `gst_mini_object_unref`.

## Fase 3 (en curso) — bloques
1. ✅ Estructura, tema Graphite (`src/AnalizadorMatch.App/Theme/Graphite.axaml`) y ventana principal.
2. ✅ Gestor de proyectos + nuevo proyecto (conectar `LongoMatch.Services`, `MultimediaToolkit`).
3. Pantalla de análisis: reproductor (`GstPlayer` + `WindowHandle`/NativeControlHost), etiquetado, línea temporal, listas, filtros.
4. Editores de paneles y equipos, estadísticas, preferencias; plantilla propia de fútbol sala
   (fases de juego + ABP: banda larga/media/corta, córner, falta, 10 m, penalti, saque de meta).
Extras acordados para la fase 3: búsqueda global (Ctrl+K) y autoguardado/deshacer.
Diseño de referencia: `docs/desarrollo/diseno/maqueta-analisis.html`. Exportar `AVALONIA_TELEMETRY_OPTOUT=1` al compilar.

## Siguiente trabajo
Fase 2 completada (reproductor, descubridor, fotogramas, renderizador/conversor `GstVideoEditor`,
remultiplexor, `MultimediaToolkit`). Siguiente: **fase 3, interfaz Avalonia** con paridad funcional
con el Programa A, conectando `LongoMatch.Services` al `MultimediaToolkit`.
Fase 4 incluye ahora también la captura en directo (`ICapturer`: mfvideosrc, decklinkvideosrc,
rtspsrc) y el multicámara (`IMultiPlayer`), que hoy lanzan `NotSupportedException`.
Pendiente de verificar en Windows real: `d3d11videosink` con `WindowHandle` y el runtime GStreamer MSVC x64.

Notas del renderizador (no deshacer): búsqueda mediante rama tee→fakesink + pad probes y válvulas
(los muxers no admiten seek); audio PCM en fragmentos y codificado una vez; silencio medido sobre la
duración real del vídeo; x264 sin fotogramas B; `identity eos-after` y `videorate rate` NO sirven
para recortar o cambiar velocidad (probado).

## Comandos
```
dotnet build AnalizadorMatch.sln
dotnet test AnalizadorMatch.sln
```
En Windows hace falta el runtime de GStreamer 1.x (MSVC x64) en el PATH para los tests de multimedia.

## Estado al 11/12/2026 (fin de sesión)
- Fase 3 COMPLETA (ver docs/CHANGELOG.md). 22 pruebas de app + core/services en verde.
- Línea temporal: pista única con 3 niveles fijos (TimelineViewModel.LEVELS), regla fija aparte (IsRuler).
- Siguiente: fase 4 → 1) listas de reproducción + exportar/renderizar (GstVideoEditor ya existe; botones retirados de la barra superior hasta entonces),
  2) dibujo sobre el vídeo (LongoMatch.Drawing portado), 3) captura en directo y multicámara (MultimediaToolkit lanza NotSupportedException).
- Luego fase 6 (instalador con GStreamer incluido) y fase 7 (QA y documentación).
- Pendientes menores: fotos de jugadores/escudo; nombres por defecto de equipos en inglés («Player 1»).
- Idea acordada (fase nueva antes del instalador): minutaje leyendo el marcador del pabellón. Muestra: docs/muestras/marcador-ejemplo-1.mp4
  (cámara fija 1080p, marcador LED físico ~100 px, dígitos ~8 px, red delante). OCR genérico no servirá: usar detección de CAMBIO por
  segundo en la zona del reloj (en marcha/parado) + valor inicial confirmado por el usuario; plantillas de dígitos aprendidas por vídeo
  como mejora. Zonas de goles/faltas: cambio = posible gol/falta. Colores varían por pabellón: no depender del color.
  Plan B: tecla reloj parado/en marcha. Resto de la fase: zona de la pista en eventos, quintetos/minutos, contador de faltas, informe PDF.
- Muestras 2 y 3 (docs/muestras): en la 2 el marcador (panel negro junto al videomarcador) está apagado → partido sin crono;
  en la 3 marcador LED pequeño, aún más lejos (~40 px). Requisito del usuario: DOS modos de minutaje:
  a) automático por marcador (zona dibujada por el usuario), b) sin crono: tiempo corrido desde el saque + tecla parar/reanudar opcional.
- Corrección: clip 2 SÍ tiene marcador (pantalla LED, reloj blanco sobre fondo claro, ~10:44, cable delante). Detección de cambio
  (4 fps, zona 44x18 en 1096,268): parado ~13 s y luego picos claros cada segundo → funciona. Clip 3 (LED verde 19:38, goles rojos,
  parte «1»; zona 32x12 en 1053,200): se lee bien a ojo, pero la señal de cambio es ruidosa → mirar solo el dígito de segundos y
  recuadro preciso del usuario.
- FLUJO ACORDADO del minutaje (al abrir/crear proyecto):
  1) Búsqueda automática del marcador (zona que cambia 1 vez/s).
  2) Si no lo encuentra: pedir recuadro manual Y ofrecer «vídeo sin crono» (tiempo corrido + tecla parar/reanudar).
  3) Si lo encuentra: pantalla de carga con progreso que analiza muchos fotogramas para validar (y leer dígitos);
     luego confirmación del usuario (recorte ampliado + valor leído). No prometer 100 %: siempre confirmación y corrección.
  4) Zona dedicada «Marcador» en la interfaz (fuera del vídeo): reloj de partido, goles, faltas, parte, sincronizado con la
     posición del vídeo; con miniatura del recorte real para comprobar.
