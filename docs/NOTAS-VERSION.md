# Futsal5 Lab 1.0.0

Primera versión pública. Análisis de partidos de fútbol sala en Windows 10/11 de 64 bits.

## Instalación
1. Descarga `Futsal5Lab-1.0.0-setup-win64.exe` y ábrelo.
2. Si el equipo no tiene GStreamer (el motor de vídeo), el instalador ofrece descargarlo e instalarlo (unos 500 MB).
3. Abre Futsal5 Lab desde el escritorio o el menú Inicio.

Windows puede avisar de que el instalador no está firmado («Windows protegió su PC»): pulsa «Más información» y «Ejecutar de todas formas».

## Qué incluye
- Proyectos por partido con el vídeo, los equipos y la competición.
- Minutaje leyendo el reloj del marcador del pabellón, o tiempo corrido desde el saque si no hay crono.
- Panel de etiquetado de fútbol sala por fases (ataque, defensa, transiciones, ABP, disciplina) con atajos de teclado.
- Zona de la pista en cada acción y mapas de calor.
- Quinteto inicial, cambios (sale/entra), portero-jugador con su tiempo y tarjetas con inferioridad de 2 minutos.
- Estadísticas del partido, de jugadores (minutos, +/−, valoración PIR, tarjetas) y de quintetos.
- Exportación a Excel y a PDF; resumen de temporada.
- Exportación de clips y listas guardadas.
- Exportar e importar partidos (`.f5l`, también proyectos `.lgm` de LongoMatch) para llevarlos a otro ordenador; «Buscar vídeo…» si el vídeo se ha movido.
- Autoguardado de cada cambio, con el aviso «✓ Guardado» en la barra de estado.
- **Mis equipos**: varios equipos (Sénior, Juvenil…) con sus partidos, temporadas y estadísticas separados.
- Plantilla del equipo escrita o pegada de una vez («Pegar plantilla…» en Plantillas).
- Acerca de (versión, licencia, código fuente), aviso si algo falla con acceso al registro, y aviso de versiones nuevas (se puede desactivar).

## Límites conocidos
- Solo Windows x64.
- El instalador no está firmado digitalmente.
- La lectura del reloj puede desfasar 1–2 s en marcadores muy pequeños o con poco contraste; la app pide confirmación y permite corregirlo.

## Licencia
GPL v3 o posterior. Avisos de terceros en `THIRD-PARTY-NOTICES.md`.
