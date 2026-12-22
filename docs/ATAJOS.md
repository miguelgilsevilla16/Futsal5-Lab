# Atajos de teclado — AnalizadorMatch

Inventario de los atajos actuales, tomado de `src/AnalizadorMatch.App/Views/MainWindow.axaml`
(`Window.KeyBindings`) y de `MainWindow.axaml.cs`. Si cambia un atajo, actualizar este documento.

## Ventana principal (siempre activos)

| Atajo | Acción |
|---|---|
| F1 | Mostrar u ocultar el panel izquierdo |
| F3 | Mostrar u ocultar el panel derecho |
| F4 | Mostrar u ocultar la línea temporal |
| Ctrl+1 | Sección Proyectos |
| Ctrl+2 | Sección Análisis |
| Ctrl+3 | Sección Paneles de etiquetado |
| Ctrl+4 | Sección Equipos |
| Ctrl+5 | Sección Estadísticas |
| Ctrl+K | Búsqueda global |
| Ctrl+Z | Deshacer |
| Ctrl+Y o Ctrl+Mayús+Z | Rehacer |
| Ctrl+P | Parar o reanudar el reloj del partido |

Nota: en el XAML los atajos de sección están escritos como `Ctrl+D1` … `Ctrl+D5`, que son las
mismas teclas 1 a 5 de la fila superior. Las pestañas muestran la misma combinación en su tooltip.

## Reproductor y selección (ventana de análisis)

| Atajo | Acción |
|---|---|
| Espacio | Reproducir o pausar |
| Flecha derecha | Fotograma siguiente |
| Flecha izquierda | Fotograma anterior |
| Mayús+Flecha derecha | Saltar hacia delante |
| Mayús+Flecha izquierda | Saltar hacia atrás |
| M | Silenciar o activar el sonido (si ningún botón del panel usa la M; en fútbol sala la M es la roja) |
| Intro (Enter) | Reproducir el elemento seleccionado |
| Supr o Retroceso | Borrar el elemento seleccionado |
| Escape | Cerrar la pregunta de zona abierta |

Espacio, Intro, Supr y Retroceso solo actúan en la pestaña Análisis, sin ninguna ventana abierta encima y sin un campo de texto en edición.

## Cuadro de búsqueda (Ctrl+K)

| Tecla | Acción |
|---|---|
| Flecha arriba / abajo | Moverse por los resultados |
| Intro | Ir al resultado seleccionado |
| Escape | Cerrar la búsqueda |

## Línea temporal (ratón con teclas)

| Acción | Efecto |
|---|---|
| Rueda | Desplazar las pistas en vertical |
| Mayús+rueda | Desplazar en horizontal |
| Ctrl+rueda | Zoom de la línea temporal (entre 0,5× y 60×) |

## Etiquetado por teclado

Cada botón del panel de etiquetado puede tener asignada una tecla en el editor de plantillas.
No hay una lista fija: las teclas las define cada plantilla.

- Letras (a–z) y números (0–9) etiquetan el evento del botón asignado.
- Con Mayús, Ctrl o Alt delante, la combinación exige ese modificador tal como esté guardada
  en la plantilla.
- Se aceptan teclas sin modificador solo si el botón las tiene definidas.

## Pendiente de documentar

- Los saltos de Mayús+flecha usan `SkipForwardCommand` y `SkipBackCommand`; la cantidad de segundos
  no está documentada aquí y conviene confirmarla en el código del reproductor.
