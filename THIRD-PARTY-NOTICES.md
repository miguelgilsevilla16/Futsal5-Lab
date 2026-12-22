# Avisos de terceros

AnalizadorMatch se distribuye bajo la **GNU GPL v3 o posterior** (ver `LICENSE`). Es una obra derivada de LongoMatch 1.1.1, publicado bajo GPL v2 o posterior.

Las licencias de abajo se comprobaron el 17/12/2026 (PDFsharp y Pkcs, el 22/12/2026) en la API de nuget.org (campo `licenseExpression` de cada versión) y en el texto de NUnit en su repositorio. Antes de publicar una versión nueva, repítelo.

## Dependencias de la aplicación (incluidas en el instalador)

| Paquete | Versión | Licencia |
|---|---|---|
| Avalonia, Avalonia.Desktop, Avalonia.Skia, Avalonia.Themes.Fluent | 11.3.23 | MIT |
| Avalonia.Fonts.Inter | 11.3.23 | MIT en nuget.org (la fuente Inter va bajo SIL OFL 1.1) |
| CommunityToolkit.Mvvm | 8.4 | MIT |
| ClosedXML | 0.105.1 | MIT |
| PDFsharp-MigraDoc (incluye PDFsharp y MigraDoc) | 6.2.4 | MIT (empaquetado como MIT hasta 6.2.x; 6.5 y posteriores son AGPL y no se usan) |
| Microsoft.Extensions.Logging.Abstractions | 8.0.3 | MIT (dependencia de PDFsharp) |
| System.Security.Cryptography.Pkcs | 10.0.16 | MIT (dependencia de PDFsharp, versión fijada por seguridad) |
| HarfBuzzSharp (NativeAssets) | 8.3 | MIT |
| NGettext | 0.6.7 | MIT |
| Newtonsoft.Json | 13.0.4 | MIT |
| SkiaSharp (y NativeAssets) | 3.119.1 | MIT (binarios de Skia, BSD-3-Clause) |
| Svg.Skia | 3.2.1 | MIT |
| Svg.Controls.Skia.Avalonia | 11.3.9.5 (`11.3.*` en el proyecto) | MIT |

## Dependencias solo de pruebas (no se distribuyen)

| Paquete | Versión | Licencia |
|---|---|---|
| NUnit, NUnit3TestAdapter | 3.14.0 / 5.0.0 (y 4.3.2) | MIT (NUnit: texto de LICENSE.txt; NUnit3TestAdapter: nuget.org) |
| Moq | 4.20.72 | BSD-3-Clause (nuget.org) |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT |
| Avalonia.Headless.NUnit | 11.3.23 | MIT |

## Runtime de GStreamer (no va dentro del instalador)

El instalador descarga e instala el runtime oficial de GStreamer 1.28.9 (MSVC x86_64) desde gstreamer.freedesktop.org si no está presente. GStreamer se distribuye bajo **LGPL 2.1 o posterior**, con algunos plugins bajo GPL. Al instalarlo, el usuario obtiene sus licencias con el propio runtime.

## Código portado de LongoMatch

Código del Programa A (LongoMatch 1.1.1, GPL v2 o posterior) reutilizado como base, según `docs/DEPENDENCIAS.md`. No se usa ningún fichero, recurso ni texto del Programa B (propietario).
