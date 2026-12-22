# Diagnóstico técnico y plan de desarrollo

Fecha: 7 de diciembre de 2026 · Rama: `desarrollo` · Original intacto en la etiqueta `original-1.1.1`

---

## 1. Resumen ejecutivo

1. **El Programa A no incluye código fuente.** Es el instalador `longomatch-x86-1.1.1.msi` (julio de 2015), más un instalador de códecs, un manual en PDF, dos plantillas (`futsal.lct` y `FUTSAL.ltt`) y 47 vídeos tutoriales.
2. **He localizado el código fuente exacto del Programa A.** La versión incrustada en el ejecutable es `1.1.1.19-1c2a5`. Corresponde al commit `1c2a578d25c19180a6a0b177f6d816965671ba1e` (22-06-2015, «Fix playback states with still images»), dentro del historial público de `longomatch-core`. La licencia es **GPL v2 o posterior**. Ese commit es la base del proyecto y está etiquetado como `original-1.1.1`.
3. **El Programa A no compila en un sistema actual.** Depende de GStreamer 0.10 (abandonado en 2013), GTK# 2, Mono 4 de 32 bits y db4o. Ninguno de estos componentes se distribuye ya en las distribuciones actuales. Dejar el proyecto en esa tecnología supondría heredar bibliotecas sin parches de seguridad.
4. **El Programa B es un binario propietario** (LongoMatch 2.3.1.11, 2026) sin código fuente. Usa .NET 10, Avalonia, Skia, GStreamer 1.x y FFmpeg. Las licencias se gestionan con Wibu CodeMeter y la nube es Azure (Longocloud). **Solo sirve como referencia funcional.** No se usará ni su código, ni sus recursos gráficos, ni sus plantillas, ni sus textos. Tampoco se tocará su sistema de licencias.
5. **Hallazgo importante:** el núcleo GPL de la versión A ya modela varias funciones «Pro»: multicámara (`MediaFileSet`, `CameraConfig`, sincronización), botones enlazados (`ActionLink`) y zoom. La interfaz libre las tenía ocultas mediante indicadores (`Config.SupportsMultiCamera`, `SupportsActionLinks`, `SupportsZoom` y `SupportsFullHD`), que activaba un complemento comercial aparte. Esos indicadores forman parte del código GPL. Activarlos y completar la implementación es un trabajo legítimo sobre software libre, sin relación con la protección del Programa B.
6. **Recomendación:** portar el núcleo GPL (unas 20.000 líneas reutilizables entre modelos, filtros, servicios y lógica de dibujo) a .NET 8 LTS. La interfaz se reescribiría con Avalonia + Skia y el motor multimedia se actualizaría a GStreamer 1.x. Sobre esa base se añadirían las funciones avanzadas con implementación propia. El resultado será obligatoriamente GPL v2+ porque es una obra derivada del Programa A.

---

## 2. Análisis del Programa A (base)

| Aspecto | Detalle |
|---|---|
| Producto | LongoMatch 1.1.1 (Fluendo S.A. / Andoni Morales), compilación del 21-07-2015 |
| Licencia | GPL v2 o posterior (cabeceras de todos los `.cs` y `COPYING`) |
| Lenguajes | C# (unas 84.000 líneas de la aplicación, sin contar OxyPlot) y C (`libcesarplayer`, 17 ficheros: reproductor, capturador y editor sobre GStreamer) |
| Runtime | Mono 4 / .NET Framework 4.5, x86 |
| Interfaz | GTK# 2 (Stetic, código generado en `gtk-gui/`) y Cairo |
| Multimedia | GStreamer 0.10 (a través de `libcesarplayer`) y avconv |
| Persistencia | Couchbase Lite .NET 1.x (JSON sobre SQLite) y db4o para migrar proyectos 0.x. Plantillas en JSON Newtonsoft con `$type` (`.lct` = panel o dashboard, `.ltt` = equipo, `.lgm` = proyecto) |
| Extensibilidad | Mono.Addins (exportadores, estadísticas) |
| Gráficas | OxyPlot (MIT, incluido en el árbol) |
| Pruebas | 48 ficheros NUnit + Moq (unas 6.100 líneas) |

**Módulos (líneas de C#):** Core 14.428 · GUI 29.316 · Drawing 9.487 · Migration 6.573 · Services 5.746 · Multimedia 3.074 · GUI.Multimedia 2.890 · Plugins.Stats 2.148 · Drawing.Cairo 1.134 · Addins/COE/Plugins ~1.850 · DB 454 · Tests 6.131.

**Arquitectura:** capas razonables. `Core` contiene el dominio, los filtros, la configuración y las interfaces. `Services` contiene los gestores de eventos, renderizado, plantillas y BD. `Drawing` es independiente del backend (`IDrawingToolkit`) y `Drawing.Cairo` es su implementación. La GUI está acoplada a GTK y el código multimedia a GStreamer 0.10. El estado global es estático (`Config`), lo que dificulta las pruebas.

**Funcionalidades presentes (1.1.1):** proyectos desde fichero, en vivo (DV, webcam, HDMI Blackmagic) y en «falso directo»; dashboards de etiquetado personalizables (categorías, subcategorías, marcador, penalizaciones, temporizadores, etiquetas); etiquetado de jugadores, alineaciones y sustituciones; línea de tiempo con periodos; filtros por categoría, etiqueta, jugador, equipo, periodo y temporizador; listas de reproducción con títulos de transición y vídeos externos; renderizado de listas y eventos; captura de fotogramas; herramienta de dibujo (línea, flecha, cruz, elipse, rectángulo, cuadrilátero, texto, contador, borrador); estadísticas (tarta, histogramas, posiciones de campo, portería); exportación CSV; atajos personalizables; gestor de bases de datos y copias de seguridad; conversor de vídeo; 34 idiomas.

**Riesgos de la base:** componentes de terceros sin mantenimiento (GStreamer 0.10, GTK 2, Mono x86, db4o), compilación imposible hoy y ausencia de pruebas de interfaz.

---

## 3. Análisis del Programa B (referencia funcional)

| Aspecto | Detalle (inventario de ficheros y metadatos, sin descompilar) |
|---|---|
| Producto | LongoMatch 2.3.1.11 (Fluendo VAS S.L. / LongoMatch), propietario |
| Runtime | .NET 10.0.9 autocontenido, Windows x64 y arm64 |
| Interfaz | Avalonia (Fluent), SkiaSharp, motor de lienzo propio (LienzoSharp), OxyPlot, Markdown.Avalonia |
| Multimedia | GStreamer 1.x (GES para la edición, D3D11/CUDA/DXVA), FFmpeg 6 (avcodec-60), openh264, dav1d |
| Persistencia | Couchbase Lite (LiteCore) |
| Licencias | Wibu CodeMeter (`Wibu.dll`, `share/wibu/*.license`), `LongoMatch.License.dll`, Plugin.InAppBilling |
| Servicios en red | Azure Blob Storage (Longocloud), servidor web Griffin (emparejamiento con la app móvil), RestSharp, NetSparkle (actualizaciones), Sentry y OpenTelemetry/Azure Monitor (telemetría) |
| Exportación Excel | EPPlus 8.5 (**licencia comercial**; no se puede usar en un proyecto GPL) |

**Política aplicada:** del Programa B solo se han consultado los nombres de ficheros, los metadatos de versión y el catálogo de cadenas de interfaz, para inventariar funciones. A esto se añade la información pública de longomatch.com. No se ha descompilado ningún ensamblado y no se reutilizará ningún recurso: ni los SVG, ni las plantillas deportivas `.lct`, ni el tutorial HTML, ni los textos.

---

## 4. Tabla comparativa de funcionalidades

Leyenda de viabilidad: **I** = implementable de forma independiente · **A** = requiere una alternativa libre · **N** = no viable (se explica el motivo).

| Funcionalidad | A 1.1.1 | B 2.3 | Viab. | Enfoque en la nueva versión |
|---|---|---|---|---|
| Proyectos, equipos y dashboards sin límite | Sí (sin límites) | Sí (planes de pago) | I | Se mantiene sin límites |
| Etiquetado con dashboards personalizables | Sí | Sí | I | Portar y modernizar el editor |
| Etiquetado de jugadores, alineaciones, sustituciones, formaciones | Sí | Sí | I | Portar |
| Línea de tiempo, periodos, temporizadores, filtros | Sí | Sí | I | Portar y mejorar (zoom de línea de tiempo, imán) |
| Listas de reproducción y renderizado | Sí | Sí, más «un fichero por elemento» | I | Portar, renderizado con GStreamer 1.x/GES o FFmpeg |
| Captura de fotogramas, exportación PNG | Sí | Sí | I | Portar |
| Exportación CSV | Sí | Sí | I | Portar |
| Estadísticas y gráficas | Sí | Sí | I | Portar con OxyPlot (MIT) |
| Análisis en vivo: webcam y HDMI | Sí (DV, Blackmagic, webcam) | Sí | I | GStreamer 1.x (`mfvideosrc`/`ksvideosrc`, `decklinkvideosrc`) |
| Análisis en vivo: cámara IP | No | Sí | I | `rtspsrc`/`souphttpsrc` |
| Conversor de vídeo | Sí | Sí | I | GStreamer/FFmpeg |
| Gestor de bases de datos y copias | Sí | Sí | I | Portar sobre el nuevo almacenamiento |
| **Multicámara (hasta 4 ángulos), sincronización** | Modelo presente, interfaz oculta | Sí (Pro) | I | Completar: reproductor de varios flujos sincronizados, cambio de ángulo por evento |
| **Botones enlazados (action links)** | Modelo presente, oculto | Sí (Pro) | I | Activar y completar en el editor de dashboards |
| **Zoom en el reproductor y en el dibujo** | Parcial (dibujo), oculto | Sí (Pro) | I | Zoom digital con desplazamiento en el reproductor (shader/Skia) |
| **Reproductor desacoplable** | No | Sí (Pro) | I | Ventana Avalonia independiente que comparte el controlador de reproducción |
| **Presentaciones** | No | Sí (Pro) | I | Secuencias de eventos, dibujos, títulos e imágenes; vista previa y renderizado |
| **Herramienta de dibujo avanzada:** foco (spotlight), lupa, ángulos, mediciones, curvas, áreas, jugador con foto, imágenes externas, duración del dibujo, enlazar jugadores | Básica | Sí | I | Nuevos objetos de lienzo propios sobre Skia; medición con calibración del campo |
| **Exportar a Excel** | Complemento obsoleto (EPPlus antiguo, sin compilar) | Sí (Pro) | A | ClosedXML (MIT) en lugar de EPPlus |
| **Importar y exportar XML de SportsCode** | No | Sí (Pro) | I/A | Implementación propia a partir de la estructura pública del XML (instancias, código, inicio, fin, etiquetas). Hay que validarla con ficheros reales del usuario |
| Importar ORTEC XML | No | Sí | A | Solo si se dispone de especificación o de ficheros de ejemplo legítimos; si no, queda pendiente |
| Marca de agua | No | Sí (no eliminable en planes bajos) | I | Marca de agua **opcional** configurable por el usuario |
| Longocloud (nube de equipo) | No | Sí (servicio de pago) | A | No se puede usar sin suscripción. Alternativa: paquete de proyecto portable (.zip) y sincronización opcional con un servidor propio (WebDAV/Nextcloud o S3/MinIO) |
| Sincronización con LongoMatch Mobile | No | Sí | N/A | El protocolo es propietario y la app móvil también. No se hará ingeniería inversa. Alternativa (fase opcional): etiquetador web propio en la red local (PWA) |
| Licencias, activación, compras integradas | No | Sí | N | No aplica: la nueva versión no tiene licencias ni límites. No se toca el sistema del Programa B |
| Actualizaciones automáticas | Comprobación de URL | NetSparkle | I | NetSparkle (MIT) con canal propio, opcional |
| Telemetría | No | Sentry, Azure Monitor | — | Sin telemetría por defecto (como mucho, informes de error locales y opcionales) |
| Plataformas | Windows x86, Linux, macOS | Windows x64/arm64 | I | Windows x64 (prioritario) y Linux x64; macOS opcional |

---

## 5. Dependencias externas y alternativas libres

| Dependencia en B | Problema | Alternativa libre propuesta | Licencia |
|---|---|---|---|
| Wibu CodeMeter / InAppBilling | Propietario; no aplica | Ninguna (no hay licencias) | — |
| Azure Blob / Longocloud | Servicio de pago de terceros | Exportar/importar paquete + WebDAV o S3 compatible (opcional) | Servidor del usuario |
| EPPlus 8 | Licencia comercial | ClosedXML | MIT |
| Couchbase Lite 3 (LiteCore) | Funciona, pero sobredimensionado | SQLite (Microsoft.Data.Sqlite) con documentos JSON y lector de la BD 1.x de A | Dominio público / MIT |
| GStreamer 1.x | Ninguno | GStreamer 1.24+ con gstreamer-sharp o P/Invoke propio | LGPL |
| Códecs H.264/AAC | Patentes en algunos países | openh264 (binario de Cisco), x264 (GPL, compatible), AAC con `avenc_aac`/`voaacenc`; VP9/AV1/Opus como opción libre | Varias |
| Sentry/OpenTelemetry | Envío de datos a terceros | Desactivado; registro local | — |

---

## 6. Decisión de arquitectura (pendiente de su aprobación)

| Opción | Ventajas | Inconvenientes | Valoración |
|---|---|---|---|
| **1. Resucitar la pila original** (Mono + GTK# 2 + GStreamer 0.10) | Menos cambios de código | Componentes abandonados y sin parches; no hay paquetes actuales; imposible cumplir «segura y mantenible» | Descartada |
| **2. Portar a .NET 8 LTS + Avalonia + Skia + GStreamer 1.x** | Reutiliza el núcleo GPL (dominio, filtros, servicios, dibujo abstracto); multiplataforma; mantenida; compatible con los ficheros de A | Hay que reescribir la GUI (unas 29.000 líneas GTK) y la capa multimedia en C | **Recomendada** |
| 3. Reescritura total con otra tecnología (Electron/Tauri + web) | Interfaz web moderna | No reutiliza casi nada; la compatibilidad con los datos de A tendría que reimplementarse; reproducción precisa fotograma a fotograma más difícil | No recomendada |

### Arquitectura propuesta (opción 2)

```
src/
  <Nombre>.Core            netstandard2.1/net8.0 – dominio, filtros, serialización compatible con A (portado)
  <Nombre>.Services        lógica de aplicación, gestores, comandos, MVVM ViewModels (portado + nuevo)
  <Nombre>.Storage         SQLite + JSON; importador de la BD Couchbase Lite 1.x y plantillas .lct/.ltt/.lgm
  <Nombre>.Drawing         objetos de lienzo y herramientas (portado) + nuevas herramientas avanzadas
  <Nombre>.Drawing.Skia    backend de IDrawingToolkit sobre SkiaSharp (sustituye a Cairo)
  <Nombre>.Multimedia      interfaces de reproductor, capturador, editor y descubridor
  <Nombre>.Multimedia.GStreamer  implementación GStreamer 1.x (sustituye a libcesarplayer)
  <Nombre>.Export          CSV, Excel (ClosedXML), SportsCode XML, paquete de proyecto
  <Nombre>.App             interfaz Avalonia (MVVM, CommunityToolkit.Mvvm), tema e identidad propios
tests/
  *.Tests                  xUnit/NUnit (pruebas originales portadas) + Avalonia.Headless para la interfaz
installer/
  windows/ (NSIS, se compila desde Linux)  linux/ (AppImage y .deb)
docs/
```

Mejoras transversales: inyección de dependencias en lugar del `Config` estático, MVVM probable con pruebas, registro estructurado, escritura atómica de proyectos y validación de rutas y ficheros importados (seguridad frente a ficheros maliciosos: JSON con `$type` restringido mediante `SerializationBinder` de lista blanca).

---

## 7. Plan de desarrollo por fases

Cada fase termina con: pruebas automatizadas en verde, una prueba funcional real, revisión de código y de seguridad, un commit y la actualización del historial de versiones.

### Fase 0 — Preservación y entorno ✅ (hecho)
- Repositorio con el original intacto (`original-1.1.1`) y la rama `desarrollo`.
- Diagnóstico y plan (este documento).

### Fase 1 — Núcleo modernizado y compatibilidad de datos ✅ (completada)

> Revisión: 1.1.1 guarda los datos en `FileDB` (JSON en carpetas `.ldb`), no en Couchbase. Se conserva ese formato en lugar de migrar a SQLite.

| Campo | Contenido |
|---|---|
| Descripción | Portar `Core`, la parte no gráfica de `Services` y `Drawing` (abstracto) a .NET 8. Serialización compatible con `.lct`, `.ltt` y `.lgm` de A. Nuevo almacenamiento SQLite e importador de la BD Couchbase Lite 1.x |
| Prioridad / complejidad | Crítica / Alta |
| Archivos | `src/*.Core`, `src/*.Storage`, `src/*.Drawing`, `tests/*`; se toma como origen `LongoMatch.Core`, `LongoMatch.DB`, `LongoMatch.Drawing` y `Tests/` |
| Dependencias | Newtonsoft.Json (MIT), Microsoft.Data.Sqlite (MIT), xUnit/NUnit, Moq/NSubstitute |
| Método | Migración por módulo; sustituir las APIs de Mono y GTK (`Mono.Unix.Catalog` → NGettext; `Gdk.Pixbuf` → SkiaSharp); `SerializationBinder` que mapea los tipos `LongoMatch.Core.*` antiguos a los nuevos |
| Pruebas | Portar las 48 suites originales; cargar las plantillas `futsal.lct` y `FUTSAL.ltt` del Programa A; ida y vuelta (cargar, guardar, cargar); fuzzing básico de ficheros malformados |
| Riesgos | APIs de Mono sin equivalente directo; diferencias de serialización de imágenes y colores |

### Fase 2 — Motor multimedia (GStreamer 1.x) ✅ (completada; captura en directo y multicámara movidas a la fase 4)
| Campo | Contenido |
|---|---|
| Descripción | Reproductor (búsqueda precisa, avance por fotograma, velocidad 0,1×–2×, reproducción de segmentos), descubridor de medios, renderizado de listas y eventos, conversor y captura (webcam, HDMI, IP) |
| Prioridad / complejidad | Crítica / Muy alta |
| Archivos | `src/*.Multimedia`, `src/*.Multimedia.GStreamer`; se toman como referencia `libcesarplayer/*.c` y `LongoMatch.Multimedia` |
| Dependencias | GStreamer 1.24+ (LGPL), gstreamer-sharp o P/Invoke propio, GES u FFmpeg para la edición |
| Método | Pipelines `playbin3`/`appsink` con salida de vídeo hacia una superficie Skia/OpenGL de Avalonia; edición con `nle`/GES o FFmpeg; codificación H.264/AAC o alternativas libres |
| Pruebas | Pruebas de integración con vídeos sintéticos (`videotestsrc`) y con los tutoriales MP4 de A; precisión de búsqueda (±1 fotograma); duración y códec del resultado renderizado; liberación de recursos (sin fugas) |
| Riesgos | Distribución de GStreamer en Windows (unos 100 MB); diferencias de decodificación por hardware; patentes de códecs |

### Fase 3 — Interfaz nueva (Avalonia) con paridad funcional con A
| Campo | Contenido |
|---|---|
| Descripción | Bienvenida, gestor de proyectos, nuevo proyecto, editores de dashboard y equipo, vista de análisis (reproductor, línea de tiempo, dashboard, listas), filtros, editor de eventos, herramienta de dibujo básica, estadísticas, preferencias, atajos e idiomas (catálogos `.po` de A) |
| Prioridad / complejidad | Crítica / Muy alta |
| Archivos | `src/*.App/**` (Views, ViewModels, tema), `src/*.Drawing.Skia` |
| Dependencias | Avalonia 11 (MIT), SkiaSharp (MIT), CommunityToolkit.Mvvm (MIT), OxyPlot.Avalonia (MIT) |
| Método | MVVM; identidad visual propia (paleta, tipografía libre, iconos propios o de Lucide/Material Symbols, de licencia libre); temas claro y oscuro |
| Pruebas | Avalonia.Headless (navegación, comandos, flujos de etiquetado); prueba manual guiada en Windows |
| Riesgos | Volumen de trabajo; rendimiento de la línea de tiempo con miles de eventos (virtualización) |

### Fase 4 — Funcionalidades avanzadas (equivalentes a B)
| Función | Prioridad | Complejidad | Método resumido | Pruebas clave |
|---|---|---|---|---|
| Multicámara (4 ángulos) y sincronización | Alta | Alta | Varios pipelines con un reloj compartido; desfases por ángulo (`CameraConfig`); selector de ángulo por evento | Desviación de sincronía < 1 fotograma tras búsquedas |
| Botones enlazados | Alta | Media | Activar `ActionLink` y editor visual de enlaces | Las pruebas `TestActionLink` existentes y otras nuevas |
| Zoom en el reproductor | Alta | Media | Transformación de la superficie de vídeo (escala y desplazamiento) | Coordenadas de dibujo coherentes con el zoom |
| Reproductor desacoplable | Media | Media | Ventana independiente vinculada al mismo controlador | Estado sincronizado entre ventanas |
| Presentaciones | Alta | Alta | Modelo propio (diapositiva = evento, dibujo, título o imagen), vista previa y renderizado | Ida y vuelta y vídeo final válido |
| Dibujo avanzado (foco, lupa, ángulos, medición calibrada, curvas Bézier, áreas, jugador con foto, imágenes externas, duración) | Alta | Alta | Nuevos `CanvasObject` propios | Geometría (ángulos y distancias), serialización |
| Exportación a Excel | Alta | Baja | ClosedXML: hojas de línea de tiempo, estadísticas de proyecto, equipo y jugadores | Abrir el fichero generado y validar los valores |
| SportsCode XML | Media | Media | Lector y escritor propios, con tolerancia a variantes | Ida y vuelta; ficheros reales que aporte usted |
| Marca de agua opcional | Baja | Baja | Superposición en el renderizado | Presencia y ausencia según la configuración |
| Cámara IP en directo | Media | Media | `rtspsrc` con reconexión | Prueba con un servidor RTSP local (`mediamtx`) |

### Fase 5 — (Eliminada por decisión del usuario: sin alternativas a la nube ni al móvil)
- Paquete de proyecto portable (`.zip` con proyecto, plantillas y, opcionalmente, clips).
- Sincronización opcional con WebDAV/Nextcloud o S3 (MinIO), con credenciales guardadas mediante DPAPI o libsecret.
- (Más adelante) etiquetador web en la red local como alternativa a la app móvil.

### Fase 6 — Empaquetado e instalación
- Windows x64: publicación autocontenida y instalador NSIS (se puede generar desde Linux) con GStreamer incluido; Linux: AppImage y `.deb`.
- Actualizaciones opcionales con NetSparkle (MIT) y canal propio.

### Fase 7 — Control de calidad y entrega
- Pruebas de regresión completas, revisión de seguridad, rendimiento (memoria y CPU con partidos de 90 minutos y más de 2.000 eventos).
- Manual de usuario, documentación técnica, dependencias y licencias (`THIRD-PARTY-NOTICES`), historial de versiones, informe de pruebas, tabla comparativa final y limitaciones pendientes.

---

## 8. Licencias: obligaciones

- La nueva versión es **obra derivada de GPL v2+**. Hay que distribuirla bajo GPL (se propone GPL v3+, permitido por la cláusula «o posterior») junto con el código fuente completo. Puede venderse, pero cualquiera puede redistribuirla.
- **Marca:** «LongoMatch» es una marca de Fluendo/LongoMatch. La GPL cubre el código, no la marca. La nueva versión necesita **nombre y logotipo propios**, y conviene mantener la atribución de autoría del código original en `AUTHORS` y en las cabeceras.
- Todas las dependencias nuevas serán compatibles con la GPL (MIT, BSD, Apache 2.0 solo con GPL v3, LGPL).
- Del Programa B no se copiará nada: ni código, ni SVG, ni plantillas, ni textos, ni el diseño exacto de la interfaz.

---

## 9. Riesgos y limitaciones del entorno de trabajo

| Riesgo | Impacto | Mitigación |
|---|---|---|
| Este entorno de trabajo es Linux: puedo compilar para Windows, generar el instalador y ejecutar pruebas automáticas (incluidas las de interfaz sin pantalla y las de GStreamer en Linux), pero **no puedo ejecutar la aplicación en Windows aquí** | Medio | Verificación final en su equipo Windows (con su permiso, mediante control del escritorio, o con una lista de comprobación guiada) |
| Volumen: unas 50.000 líneas que portar o reescribir más las funciones nuevas | Alto | Entregas por fases, cada una utilizable y probada; varias sesiones de trabajo |
| Precisión y rendimiento multimedia en Windows (decodificación por hardware) | Medio | Pruebas con sus vídeos reales; posibilidad de usar el decodificador por software |
| Formatos de terceros sin especificación pública (ORTEC, variantes de SportsCode) | Medio | Implementar solo con ficheros de ejemplo legítimos; documentarlo como limitación |
| Patentes de códecs (H.264/AAC) según el país de distribución | Bajo/Medio | openh264 de Cisco; opción de formatos libres |

---

## 10. Decisiones

| Decisión | Estado | Valor |
|---|---|---|
| Arquitectura | **Decidida por el usuario** | Opción 2 sobre **.NET 10 LTS** (en lugar de .NET 8) + Avalonia + Skia + GStreamer 1.x |
| Nombre del producto | **Decidido por el usuario** | **AnalizadorMatch** (centralizado en un único fichero de marca). Los espacios de nombres y ensamblados portados conservan `LongoMatch.*` internamente para garantizar la compatibilidad bidireccional de ficheros `.lct`, `.ltt` y `.lgm` con el Programa A; la interfaz no mostrará esa marca |
| Licencia | Supuesto provisional | GPL v3+ |
| Plataformas | **Decidido por el usuario** | Windows x64 (Linux y macOS fuera de alcance; el instalador será solo para Windows) |
| Nube y móvil | **Decidido por el usuario** | Ninguna alternativa: se elimina la fase 5. Longocloud y la sincronización con la app móvil quedan fuera del alcance y figurarán como limitación |

## 11. Bloqueo del entorno (7-12-2026) — RESUELTO

> Resuelto el mismo día: nuget.org y gstreamer.freedesktop.org ya son accesibles.


El proxy de red de este espacio de trabajo **deniega por política el acceso a nuget.org** (HTTP 403). Sin NuGet no se pueden obtener Avalonia, SkiaSharp, Newtonsoft.Json ni NUnit, y la fase 1 no puede compilarse ni probarse aquí. No se ha intentado ningún rodeo.

Formas de desbloquearlo:
1. Permitir `api.nuget.org`, `www.nuget.org` y `globalcdn.nuget.org` (y, para la fase 2, `gstreamer.freedesktop.org`) en la configuración de acceso a red de Claude. En organizaciones, esto lo hace un propietario en Admin settings → Capabilities.
2. O bien compilar en su propio equipo con el SDK de .NET 10, conectando una carpeta del proyecto a esta conversación desde la app de escritorio de Claude.
