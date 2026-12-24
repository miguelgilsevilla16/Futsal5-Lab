<p align="center"><img src="docs/marca/logo.png" alt="Futsal5 Lab" width="320"></p>

# Futsal5 Lab

Análisis de vídeo de partidos de **fútbol sala** para entrenadores y analistas, en Windows. Se etiqueta el partido mientras se ve el vídeo, con atajos de teclado. La app lleva el minutaje leyendo el reloj del marcador del pabellón y saca las estadísticas del equipo, de los jugadores y de los quintetos, que se exportan a Excel y PDF.

![Pantalla de proyectos](docs/capturas/proyectos.png)

![Estadísticas de un partido](docs/capturas/estadisticas.jpg)

## Descargar
La versión más reciente está en [Releases](https://github.com/miguelgilsevilla16/Futsal5-Lab/releases): descarga `Futsal5Lab-<versión>-setup-win64.exe` y ábrelo.

- Requisitos: Windows 10 u 11 de 64 bits.
- El instalador incluye .NET. Si falta **GStreamer** (el motor de vídeo, unos 500 MB), ofrece descargarlo de gstreamer.freedesktop.org.
- El instalador no está firmado: si Windows avisa («Windows protegió su PC»), pulsa «Más información» y luego «Ejecutar de todas formas».

Primeros pasos: [Guía rápida del entrenador](docs/MANUAL.md) (también en PDF, en el menú Inicio).

## Qué hace
- **Proyectos** por partido, con el vídeo, los equipos, la competición y la temporada.
- **Minutaje** con el reloj del marcador leído del vídeo (con confirmación y corrección) o, sin marcador, con el tiempo corrido desde el saque.
- **Panel de fútbol sala** por fases: ataque, defensa, transiciones, ABP, finalización y disciplina, con una tecla por acción.
- **Zona de la pista** en cada acción y **mapas de calor**.
- **Quinteto** inicial, cambios (sale/entra), **portero-jugador** con su tiempo, y **tarjetas** con los 2 minutos de inferioridad.
- **Estadísticas** del equipo, de los jugadores (minutos, +/−, valoración con pesos editables, tarjetas) y de los quintetos; resumen de **temporada**.
- **Exportación** a Excel, PDF y CSV, y de clips de vídeo.

![Informe PDF: jugadores y quintetos](docs/capturas/informe-pdf.png)

## Compilar desde el código
Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/) y el runtime de [GStreamer 1.x](https://gstreamer.freedesktop.org/download/) MSVC x64 en el `PATH` (solo hace falta para reproducir vídeo y para las pruebas de multimedia).

```
dotnet build Futsal5Lab.sln
dotnet test Futsal5Lab.sln
dotnet run --project src/Futsal5Lab.App
```

Instalador: `installer/build.sh <versión>` (necesita `makensis`). Las pruebas en Windows y el instalador se generan también en GitHub Actions (`.github/workflows/pruebas-windows.yml`).

Estructura:
- `src/Futsal5Lab.App`: interfaz (Avalonia).
- `src/Futsal5Lab.Core`: modelo y almacenamiento.
- `src/Futsal5Lab.Multimedia.GStreamer`: reproductor y vídeo, con P/Invoke propio sobre GStreamer.
- `Tests/`: pruebas automáticas.
- El código original de LongoMatch 1.1.1 que no se portó se retiró del árbol; sigue en el historial de git.

Documentación: [historial de cambios](docs/CHANGELOG.md), [atajos de teclado](docs/ATAJOS.md), [dependencias](docs/DEPENDENCIAS.md) y notas de desarrollo en [docs/desarrollo](docs/desarrollo).

## Licencia
**GNU GPL v3 o posterior** ([COPYING](COPYING)). Futsal5 Lab es una obra derivada de LongoMatch 1.1.1 (GPL v2 o posterior; su README original está en [docs/desarrollo](docs/desarrollo/README-LongoMatch-original)), de Andoni Morales Alastruey y colaboradores ([AUTHORS](AUTHORS)). Las licencias de las bibliotecas que usa están en [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

No es un producto de los autores de LongoMatch ni está afiliado a ellos.
