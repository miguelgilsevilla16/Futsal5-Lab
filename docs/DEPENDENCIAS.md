# Dependencias y licencias

Futsal5 Lab se distribuye bajo **GPL v3 o posterior** (obra derivada de LongoMatch 1.1.1, GPL v2 o posterior).

| Componente | Uso | Licencia | Compatible GPL v3 |
|---|---|---|---|
| Newtonsoft.Json 13.0.4 | Serialización compatible con ficheros del Programa A | MIT | Sí |
| SkiaSharp 3.119.1 (+ NativeAssets) | Imágenes y dibujo | MIT | Sí |
| Svg.Skia 3.2.1 | Carga de imágenes SVG | MIT | Sí |
| NGettext 0.6.7 | Traducciones `.mo` | MIT | Sí |
| NUnit 3.14 / NUnit3TestAdapter | Pruebas | MIT | Sí (solo desarrollo) |
| Moq 4.20.72 | Pruebas | BSD-3-Clause | Sí (solo desarrollo) |
| Microsoft.NET.Test.Sdk | Pruebas | MIT | Sí (solo desarrollo) |
| ClosedXML 0.105.1 | Exportación de estadísticas a Excel (.xlsx) | MIT | Sí |
| PDFsharp-MigraDoc 6.2.4 | Informe PDF del partido | MIT | Sí |
| System.Security.Cryptography.Pkcs 10.0.16 | Dependencia de PDFsharp; se fija para corregir GHSA-846f-f764-76mx y GHSA-2fmv-rv2c-59x7 de la 8.0.1 | MIT | Sí |
| — (no usar) PDFsharp/MigraDoc 6.5.x y 7.x preview | — | AGPL-3.0 | No: incompatible con la distribución del proyecto sin revisión |

Recursos reutilizados del Programa A (GPL): código fuente de `longomatch-core` (commit `1c2a578`),
catálogos de traducción `.po/.mo`. **No** se usa ningún fichero, recurso ni texto del Programa B.

## Logo
`docs/marca/` y `src/Futsal5Lab.App/Assets/marca/` (logo e icono): aportados por el autor del proyecto (imagen generada con Google Gemini y recortada). Se distribuyen con la app como parte del proyecto.
