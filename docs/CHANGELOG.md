# Historial de versiones — AnalizadorMatch

## [Sin publicar] — rama `desarrollo`

### Fase 2 (en curso): motor multimedia GStreamer 1.x
- Nueva capa propia de P/Invoke sobre la API C de GStreamer 1.x (`src/LongoMatch.Multimedia.GStreamer`),
  sin bindings de terceros; sustituye a libcesarplayer + GStreamer 0.10. Comprueba el ABI
  (estructura de GstMessage) al iniciar en lugar de suponerlo.
- **Descubridor** (`GstDiscoverer`): duración, resolución, fps, relación de aspecto de píxel,
  códecs, contenedor y miniatura. Validado con los tutoriales MP4 reales del Programa A.
- **Capturador de fotogramas** (`GstFramesCapturer`): búsqueda precisa o a fotograma clave,
  corrección de píxel no cuadrado, escalado manteniendo proporción.
- **Reproductor** (`GstPlayer`) con la misma semántica que el original: búsqueda precisa
  (±1 ms en pruebas), avance/retroceso fotograma a fotograma, cámara lenta y rápida sin
  saltos de posición, desfase por ángulo (`MediaFile.Offset`), volumen, fin de vídeo,
  errores y ventana nativa (`d3d11videosink` en Windows).
- 22 pruebas con vídeos generados al vuelo (estables en 6 ejecuciones consecutivas).

### Fase 1 (completada): núcleo, servicios y motor de lienzo

#### Fase 1b — Servicios, almacenamiento y lienzo
- `LongoMatch.Services` y `LongoMatch.Drawing` portados a .NET 10 (`src/`).
- **Almacenamiento:** se conserva el formato real del Programa A (`FileDB`: una carpeta
  `.ldb` por base de datos, con índice JSON y un JSON por proyecto). Las bases de datos
  existentes del Programa A se usan sin conversión. (El plan inicial preveía SQLite, pero
  1.1.1 no usaba Couchbase ni SQLite; mantener el formato es más compatible y seguro.)
- **C# 13 fijado** en el código portado: en C# 14 `field` pasó a ser palabra clave en
  accesores y cambiaba el significado del código original (detectado en `PlayersTaggerObject`).
- **Seguridad — path traversal:** los nombres de plantillas y equipos (que vienen dentro
  de ficheros importados) y los nombres de bases de datos se usaban como nombres de
  fichero sin validar; un `.lct` manipulado podía escribir o borrar ficheros fuera de su
  carpeta. Ahora todo pasa por `SafePaths` (un solo segmento, sin `..`, sin caracteres
  ni nombres reservados de Windows, y comprobación de que la ruta final queda dentro).
- **Pruebas de servicios:** 39 pruebas originales portadas (reproductor, renderizado,
  plantillas, almacenamiento, actualizaciones) + 8 de la base de datos `FileDB` que el
  original tenía sin compilar (adaptadas a la API real) + 20 de seguridad de rutas.
  Correcciones en pruebas heredadas: esperar a las búsquedas con limitación de 80 ms
  (diseño intencionado del `Seeker`), liberar un controlador huérfano que contaminaba
  otra prueba y esperar `ProjectNotFoundException` (contrato real de `GetProject`).

#### Fase 1a — núcleo
- `LongoMatch.Core` portado de Mono/.NET 4.5 + GTK# a **.NET 10** (`src/LongoMatch.Core`).
  - `Gdk.Pixbuf` → **SkiaSharp** (`Common/Image.cs`). Las imágenes se siguen guardando como PNG
    y se admiten SVG (rasterizados con Svg.Skia), igual que en el original.
  - `Mono.Unix.Catalog` → catálogo gettext propio sobre **NGettext** (`Common/Catalog.cs`);
    los ficheros `.mo` del Programa A funcionan sin cambios.
  - Tabla de teclas propia con los mismos códigos (keysyms X11) que usaba GDK
    (`Common/Keyboard.cs`): los atajos guardados en ficheros antiguos siguen siendo válidos.
- **Seguridad**
  - La deserialización JSON con `$type` solo acepta tipos de la aplicación y colecciones
    estándar (`Common/SafeTypeBinder.cs`). En el original, un proyecto o plantilla
    manipulado podía instanciar tipos arbitrarios de .NET (ejecución de código).
  - Eliminado `BinaryFormatter` (inseguro y retirado en .NET 10). Los documentos binarios
    de LongoMatch 0.x ya no se cargan; `Cloner` clona mediante JSON.
  - Límite de tamaño (16384 px por lado) al decodificar imágenes de ficheros externos.
- **Correcciones de errores del original**
  - `Dashboard.Timers` devolvía siempre una lista vacía.
- **Compatibilidad**: los nombres de tipo y ensamblado (`LongoMatch.Core.*`) se mantienen,
  así que las plantillas `.lct`/`.ltt` y proyectos que escribe AnalizadorMatch pueden
  abrirse también con el Programa A.
- **Pruebas**: `tests/LongoMatch.Core.Tests` — 130 pruebas originales portadas (las 21
  omitidas ya estaban marcadas como «Not implemented» en el original) + 28 nuevas de
  compatibilidad (plantillas reales `futsal.lct` y `FUTSAL.ltt`, catálogo español),
  seguridad del serializador, teclado y regresión.

### Fase 0
- Repositorio con el código exacto del Programa A (etiqueta `original-1.1.1`), rama
  `desarrollo`, diagnóstico y plan (`docs/01-ANALISIS-Y-PLAN.md`).
