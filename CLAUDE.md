# AnalizadorMatch — contexto para Claude Code

Versión avanzada e independiente de LongoMatch 1.1.1 (GPL v2+), distribuida como **AnalizadorMatch** bajo **GPL v3+**, solo **Windows x64**, sobre **.NET 10 LTS + Avalonia + SkiaSharp + GStreamer 1.x**.

Lee primero `docs/01-ANALISIS-Y-PLAN.md` (diagnóstico, tabla comparativa, fases) y `docs/CHANGELOG.md` (estado real).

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

## Siguiente trabajo (fase 2, resto)
1. Editor/renderizado de listas de reproducción (`IVideoEditor`): segmentos, títulos, imágenes, transiciones; referencia `libcesarplayer/lgm-video-editor.c`.
2. Conversor (`IVideoConverter`) y remuxer (`IRemuxer`).
3. Captura en directo (`ICapturer`): `mfvideosrc` (webcam), `decklinkvideosrc` (HDMI), `rtspsrc` (IP).
4. Multicámara (`IMultiPlayer`) y `IMultimediaToolkit` que lo une con `LongoMatch.Services`.
5. Verificar en Windows real: `d3d11videosink` con `WindowHandle`, runtime GStreamer MSVC x64 instalado.
Después: fase 3 (interfaz Avalonia), fase 4 (funciones avanzadas), fase 6 (instalador), fase 7 (QA y documentación).

## Comandos
```
dotnet build AnalizadorMatch.sln
dotnet test AnalizadorMatch.sln
```
En Windows hace falta el runtime de GStreamer 1.x (MSVC x64) en el PATH para los tests de multimedia.
