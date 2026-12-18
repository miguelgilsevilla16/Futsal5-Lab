# Guía de entrega: instalador de AnalizadorMatch para Windows

Esta guía sirve para generar el instalador `AnalizadorMatch-<versión>-setup-win64.exe` en un PC Windows x64 y pasárselo a otra persona. El instalador **no va firmado**: Windows mostrará un aviso de «editor desconocido» que hay que aceptar.

## Requisitos en el PC que genera el instalador

1. **SDK de .NET 10** (no basta el runtime). Comprueba con `dotnet --list-sdks`.
2. **NSIS 3.x** (`makensis`). Descárgalo de https://nsis.sourceforge.io y añade su carpeta al PATH.
3. Este repositorio, en la rama que vayas a entregar (ahora `limpieza-tecnica`).

## Pasos (PowerShell, desde la carpeta del repositorio)

```powershell
$v = "0.1.0"
$out = "C:\Temp\pub\AnalizadorMatch"
Remove-Item -Recurse -Force $out -ErrorAction SilentlyContinue

# 1. Publicar la app para Windows x64, autocontenida
& "C:\Program Files\dotnet\dotnet.exe" publish src\AnalizadorMatch.App -c Release -r win-x64 --self-contained true -p:Version=$v -o $out

# 2. Licencia que muestra el instalador
Copy-Item COPYING "$out\LICENSE.txt"

# 3. Generar el instalador
makensis -V2 "-DVERSION=$v" "-DSRC=$out" installer\AnalizadorMatch.nsi
```

El instalador se crea en la carpeta `installer\` del repositorio (junto al `.nsi`): `AnalizadorMatch-0.1.0-setup-win64.exe`. Es un archivo generado; no lo subas al repositorio.

## Qué hace el instalador

- Instala la app en `C:\Program Files\AnalizadorMatch` y crea accesos directos en el menú Inicio y, si se elige, en el escritorio.
- Muestra la licencia GPL v3 antes de instalar (`LICENSE`).
- Si no encuentra GStreamer 1.28.9, pregunta si quiere descargarlo de gstreamer.freedesktop.org. Sin GStreamer la app abre, pero no reproduce vídeo.
- Incluye el desinstalador en el panel de control de Windows.

## Comprobaciones antes de pasarlo

- [ ] `dotnet test AnalizadorMatch.sln` pasa en el PC de generación (en Windows, con el runtime de GStreamer en el PATH para las pruebas de multimedia).
- [ ] El instalador se ejecuta en un PC limpio (o una máquina virtual sin .NET ni GStreamer).
- [ ] Tras instalar, la app abre y carga un proyecto de prueba con un vídeo corto.
- [x] Con GStreamer instalado, la reproducción funciona (`d3d11videosink` con `WindowHandle`).
- [ ] El desinstalador borra la app desde «Aplicaciones instaladas».

## Verificado en Windows (PC de desarrollo, 17/12/2026)

- El instalador se ejecuta y completa la instalación de la app.
- GStreamer 1.28.9 se descarga con `curl.exe` y se instala en silencio con `/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /TYPE=runtime`. Muestra la barra de progreso mientras instala.
- La reproducción de vídeo funciona con GStreamer instalado (`d3d11videosink` con `WindowHandle`).

## Pendiente de verificar

- El instalador en un PC limpio (sin .NET ni GStreamer), no solo en el PC de desarrollo.
- El aviso de SmartScreen, que aparece porque el instalador no está firmado.
- La prueba `RendersClipsWithRateTitleImageAndRoi` (espera 25 fps y obtiene 20) en el PC de desarrollo. En Linux pasa.

## Licencias

Ver `LICENSE` (GPL v3 o posterior) y `THIRD-PARTY-NOTICES.md` (dependencias y GStreamer, bajo LGPL).
