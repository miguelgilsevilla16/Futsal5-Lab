# Historial de versiones — AnalizadorMatch

## [Sin publicar] — rama `desarrollo`

### Fase 1 (en curso): núcleo modernizado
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
