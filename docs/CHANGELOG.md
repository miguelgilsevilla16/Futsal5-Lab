# Historial de versiones — Futsal5 Lab

## 1.1.2 (27/12/2026)
- Marcador: se recupera el cambio 20:00→19:59 aunque las cifras estén borrosas (los minutos y los segundos cambian casi lo mismo). Comprobado con un partido real: la app iba 1 s por encima desde el saque.
- Botones «−1 s» y «+1 s»: corrigen el reloj desde el punto actual del vídeo (añaden o quitan un cambio de segundo).

## 1.1.1 (27/12/2026)
- Marcador: los fotogramas para buscar y leer el reloj se decodifican con el procesador (`force-sw-decoders`), no con la gráfica, que obliga a traer cada fotograma de vuelta a la memoria. Si no hay decodificador por software se usa el que haya. Las ventanas y los candidatos de la búsqueda se leen a la vez y el análisis usa hasta 6 lectores. Resultado comprobado con un partido real de 47 min: mismos cambios de segundo, inicio y paradas. `reloj.log` anota cuánto tarda.
- «Plantilla…» en Quinteto en pista: pone otra plantilla a un partido ya creado y conserva jugadas, cambios y reloj (mismo jugador por identificador, o por dorsal si aún era «Jugador N» o se llama igual; los que ya tienen algo marcado no se borran).
- Aviso al crear un partido, y en Quinteto en pista, si la plantilla no tiene jugadores.
- Corregido: si una plantilla no se podía guardar (falta un dorsal o está repetido) solo se avisaba dentro de «Plantillas» y el partido se creaba sin jugadores. Ahora el aviso sale en cualquier pantalla.
- Plantillas: una fila con solo el dorsal o el apellido se perdía sin avisar al guardar; ahora se avisa (o el apellido vale como nombre).

## 1.1.0 (25/12/2026)
- Actualización con un clic: el aviso de versión nueva lleva «Actualizar» en la app instalada. Descarga el instalador, comprueba su SHA-256 con el `SHA256SUMS.txt` de la release, lo lanza en silencio (Windows pide permiso) y la app se vuelve a abrir. No repone accesos directos que el usuario haya quitado. La copia portable abre la página de descarga. La 1.0.0 solo avisa: el paso a la 1.1 es manual.
- Listas de jugadas (panel izquierdo de Análisis): añadir el evento seleccionado, o cualquiera desde Estadísticas → Registro de eventos; ordenar, quitar, reproducir seguidas (cada una a su velocidad) y exportar. Son las mismas listas que en «Exportar clips».
- «Exportar clips» se puede filtrar por jugador.
- Dibujos guardados: al reproducir, el vídeo se para 3 s y enseña el dibujo (Espacio lo quita antes; se puede desactivar en Preferencias). En los vídeos exportados también, a resolución completa.
- Temporada: evolución por partido de goles, tiros, pérdidas, recuperaciones, ABP, faltas o cualquier evento, con otro dato para comparar, media y tabla; hoja «Evolución» en el Excel. Las dos partes de un partido en dos vídeos cuentan como un partido.
- Copias de seguridad automáticas de partidos, equipos y plantillas (cada semana por defecto; carpeta y frecuencia en Preferencias; se guardan las 10 últimas), «Copiar ahora» y restaurar. Antes de restaurar se guarda otra copia. Los vídeos no se copian.
- «Enviar sugerencia» (barra inferior y Preferencias): abre un formulario en el navegador (Tally). Solo se pasa la versión de la app.
- Corregido: los iconos se dibujaban casi negros sobre el fondo oscuro.
- Corregido: los títulos de las jugadas de las listas guardadas salían vacíos en el vídeo exportado.
- Registro de eventos por minuto. Excel: la hoja «Línea Temporal» añade tramo de 5 minutos y bloque (ataque, defensa, ABP…), y la nueva hoja «Eventos por minuto» es una tabla dinámica en la que se eligen arriba los eventos, el bloque o la parte, y cada tramo se despliega en minuto, evento y jugadores. PDF: dos páginas nuevas, «Registro de eventos por bloques» (una tabla por bloque) y «Todos los eventos por orden»; cada fila lleva el minuto de partido y el tiempo en el vídeo.
- Estadísticas: nueva sección «Registro de eventos» con todos los eventos del partido por orden, filtros por bloque y por evento, y clic en una fila para ir a esa jugada en Análisis (queda seleccionada en la línea temporal y el vídeo salta a ella).

## 1.0.0 (22/12/2026)
**Nuevo nombre: Futsal5 Lab** (antes AnalizadorMatch). Ejecutable, instalador (`Futsal5Lab-1.0.0-setup-win64.exe`), proyectos de código y espacios de nombres pasan a `Futsal5Lab`. Al abrir, las carpetas de datos antiguas (Documentos y AppData\Local) se trasladan a las nuevas; los ficheros guardados con el nombre anterior o por LongoMatch se siguen abriendo.
Retirado del repositorio el código original de LongoMatch que no se portó (carpetas `LongoMatch*`, libcesarplayer, oxyplot, data, po, debian y el sistema de compilación antiguo); sigue en el historial de git. Las 2 pruebas con plantillas reales de LongoMatch, antes omitidas, ahora se ejecutan.
Primera versión pública. Notas en `docs/NOTAS-VERSION.md`.
- Crear proyecto ya no congela la ventana; la app abre maximizada.
- El gol cuenta como tiro a puerta; columnas de amarillas y rojas por jugador (Excel y PDF).
- Espacio, Intro y Supr solo actúan en Análisis y fuera de campos de texto (el vídeo arrancaba solo).
- La M marca la roja (antes la tapaba el atajo de silenciar); la barra de cambio no desplaza los jugadores.
- `System.Security.Cryptography.Pkcs` 10.0.16; PDFsharp en los avisos de terceros.
- Instalador 1.0.0 con guía rápida, probado en CI sin GStreamer (instalar, abrir, desinstalar).
- Prueba de exportación: cuenta fotogramas reales en vez del fps declarado.
- «Pegar plantilla…» en Equipos: un jugador por línea («1 Juan Pérez (P)»), conserva fotos.
- Acerca de en Preferencias (versión, licencia, código, avisos de terceros, guía); licencia, avisos y guía van junto al ejecutable.
- Un error de la interfaz ya no cierra la app: aviso en la barra de estado con «Abrir carpeta del registro»; aviso si la sesión anterior terminó por un error.
- Aviso de versión nueva (consulta la última release de GitHub; desactivable).
- Resultado real en la lista de proyectos y la temporada (antes siempre 0-0); las tarjetas restan en la valoración (amarilla −1, roja −3).
- Instalador: página para elegir el acceso directo del escritorio y el del menú Inicio (los dos marcados); al terminar, «Abrir Futsal5 Lab» (sin permisos de administrador) y cómo anclarla a la barra de tareas (Windows no deja que lo haga un instalador).
- **Mis equipos** (pantalla al abrir): una tarjeta por equipo analizado con escudo, partidos, temporadas y fecha del último partido; «Crear equipo» (con plantilla de jugadores nueva o una existente), cambiar el nombre y eliminar (solo sin partidos). Al entrar en un equipo, Proyectos, Temporada, los partidos nuevos y los importados son solo suyos; arriba se ve el equipo y «cambiar». Los partidos de versiones anteriores pasan a un primer equipo con el nombre más usado como local, sin cambiar su fecha. La pestaña «Equipos» pasa a llamarse «Plantillas».
- Abrir el primer partido ya no congela la ventana: GStreamer y sus complementos se cargan al arrancar, en segundo plano. Cerrar la app es inmediato.
- Plantillas y paneles: «Nueva…» y «Duplicar…» abren una ventanita para el nombre (Intro confirma). El partido importado que ya existía entra como «(copia)».
- Logo de Futsal5 Lab: icono del ejecutable, de la ventana y de la barra de tareas, del instalador y del README (`docs/marca/`). Pantalla de carga con el logo al abrir. En Proyectos, el logo va en el centro cuando no hay partidos y al pie del panel «Nuevo proyecto» cuando los hay; el logo pequeño de la barra superior lleva a Proyectos.
- Color de la app: el turquesa del logo sustituye al azul (pestañas, foco, botones principales, casillas, barras de progreso, guía «Para empezar»). Botones principales con texto blanco a contraste 4,9:1.
- Eliminar el partido abierto lo cierra; la lista de proyectos corrige al arrancar los resultados desfasados.
- Exportar e importar partidos (Proyectos › «Exportar…» / «Importar…»): fichero `.f5l` sin el vídeo; también importa proyectos `.lgm` de LongoMatch 1.1. Si el partido ya existe entra como copia; el vídeo se busca junto al fichero importado.
- Vídeo movido o de otro ordenador: el proyecto no se abre a ciegas; aviso y botón «Buscar vídeo…» para enlazarlo de nuevo.
- Aviso «✓ Guardado HH:MM» en la barra de estado: cada cambio del partido se guarda solo.
- Editores de equipos y paneles: fila vacía al final («Nuevo jugador…», «Nueva categoría…») que se convierte en fila real al escribir el nombre; sin dorsal propuesto. Los cambios se guardan solos al cambiar de plantilla, de sección o al cerrar (antes se perdían en silencio); si no se pueden guardar, se avisa y no se pierden.
- Correcciones de la prueba como usuario (22/12/2026): «Duplicar» usa el nombre escrito; «Pegar plantilla» se cierra al aplicar; los campos de texto ya no se ponen negros al escribir; el aviso de tecla repetida dice qué categoría la usa; «Listas guardadas» se actualiza al guardar; equipos por defecto del partido nuevo (el propio de local, el genérico de visitante); el resumen de estadísticas cuenta el gol en contra como tiro rival; la temporada calcula el resultado de cada partido y su tabla de jugadores tiene cabecera.
- Partido de prueba en Windows: marcador, quinteto, 12 eventos, cambio, portero-jugador (0:12), amarilla, roja con 2 minutos con uno menos, Excel (6 hojas) y PDF (4 páginas) correctos.

### Prueba de un partido en Windows (20/12/2026)
Partido de prueba con el build `0b3763f` en el PC de desarrollo: marcador automático, inicio de parte, quinteto, 14 eventos con jugador y zona, cambio 5 por 6, portero-jugador, expulsión rival, cierre de parte, Excel y PDF.
- Funciona: guía «Para empezar», quinteto plegable, aviso al etiquetar, cambio sale/entra, pregunta y tiempo de portero-jugador (0:58), superioridad terminada por nuestro gol (0:08), Excel (6 hojas, filas de PJ y superioridad en Minutos) y PDF (4 páginas, Arial incrustada).
- Corregido: las tarjetas no dejaban elegir jugador (la ventana solo se abría para eventos con zona), así que una doble amarilla o una roja no podían sacar a nadie de pista. Ahora las tarjetas abren la ventana solo con los jugadores («¿A qué jugador?», toda la plantilla) aunque la pregunta de zona esté desactivada.
- Corregido: la ayuda de «Exportar PDF» describía el informe antiguo.

### Uso más intuitivo (20/12/2026)
- Guía «Para empezar» bajo el marcador: 1. Marcador, 2. Inicio de la 1ª parte, 3. Quinteto inicial. Cada paso es un botón que lleva a hacerlo, se marca con ✓ al completarse y la guía desaparece al final (o con «Ocultar»).
- Panel de etiquetado agrupado por fases con título: Ataque, Defensa, ABP ofensivas, ABP defensivas, Acciones, Disciplina y Otras. Ayuda de cada botón con su tecla.
- Quinteto plegable: se despliega solo cuando hace falta (quinteto inicial, cambio, porteros) y si no queda en una línea con «Marcar cambio» y «Ver jugadores».
- Los botones de las partes («1ª parte: marcar inicio…») pasan a la barra del marcador, junto al reloj.
- Aviso al etiquetar en la barra inferior: «✓ Tiro a puerta · min 12:34» con «Deshacer (Ctrl+Z)» durante 5 segundos.
- Ventana «? Atajos de teclado» (barra inferior): atajos de la aplicación y teclas de cada evento del panel. Esc la cierra; mientras está abierta las teclas no etiquetan. Esta ventana y la búsqueda (Ctrl+K) ocultan el vídeo para que no queden tapadas por él.
- Accesibilidad: todos los botones visibles tienen un nombre legible para lectores de pantalla (antes los de icono se anunciaban como «Avalonia.Controls.StackPanel»). Comprobado con una prueba que recorre la ventana.

### Tarjetas y expulsiones (20/12/2026)
- Nuevos eventos en la plantilla de fútbol sala: «Amarilla» (L), «Doble amarilla» (Mayús+L), «Roja» (M) y «Expulsión rival» (Mayús+M). Los partidos creados antes con la plantilla «Fútbol sala» los reciben al abrirlos (solo se añaden los que faltan).
- Doble amarilla o roja con el jugador asignado: el jugador sale de pista en ese instante, desaparece del banquillo y el equipo juega con 4 durante 2 minutos de partido (con crono se descuentan las paradas del reloj; sin crono, tiempo corrido) o hasta que marca el rival. El panel lo indica, permite cambios 4 por 4 y, al terminar, avisa de que puede entrar un jugador. Si se borra la tarjeta, el jugador vuelve.
- «Expulsión rival»: superioridad de 2 minutos o hasta nuestro gol.
- Estadísticas, Excel (hoja Minutos) y PDF (lectura rápida): tiempo con uno menos y con uno más, con los goles a favor y en contra en ese tiempo.

### Quinteto: cambios con «sale / entra» y portero-jugador (20/12/2026)
- Quinteto inicial: el panel pide elegir 5 (x/5). El portero lleva una «P» en su botón y se avisa si no hay portero en pista.
- Botón «Marcar cambio» siempre visible en el panel (activo con 5 en pista). Con cinco en pista los jugadores ya no entran o salen con un clic suelto: «Marcar cambio» (o un clic en un jugador) abre el cambio, se elige quién sale (rojo) y quién entra (verde) y se confirma. Se guarda como un SubstitutionEvent con In y Out por pareja (formato del Programa A). Se deshace con Ctrl+Z.
- Portero: casilla «Portero» en Equipos (escribe «Portero» en la posición; también se reconocen «POR», «PT» y «Guardameta»). El 1 es portero en las plantillas nuevas. Como cada proyecto guarda su copia de la plantilla, el botón «Porteros…» del panel marca los porteros del partido abierto.
- Portero-jugador: si sale el portero y no queda ninguno en pista, se pregunta «¿Juega con portero-jugador?». Con «Sí» el cambio se guarda con el motivo «cambio de posición» del Programa A y cuenta como tiempo de PJ hasta que vuelve a entrar un portero. Estadísticas muestra el tiempo de PJ y los goles a favor y en contra en ese tiempo; el Excel lo añade en la hoja Minutos y el PDF en la lectura rápida.

### Informe PDF con la estructura del Excel (20/12/2026)
- El PDF de Estadísticas tiene ahora el mismo contenido y colores que el Excel: banda con el partido, tarjetas KPI, comparativa con el rival (tabla y gráfico), lectura rápida (MVP, más rentable, jugador a revisar, mejor quinteto), categorías con color y gráfico, partes; en horizontal, jugadores con balance, puntería, +/−, PIR y Val./20 (verde/rojo como el Excel), quintetos con dominio y rendimiento, gráfico de minutos; y los tres mapas del campo.
- No incluye la línea temporal (en el Excel es una tabla de un evento por fila). La PIR usa los pesos de partida; en el Excel siguen siendo editables.
- Los cálculos se hacen una sola vez (`Prepare()`) para los dos informes, así que el PDF y el Excel dan las mismas cifras. Comprobado: el Excel generado es idéntico celda a celda antes y después del cambio, y el MVP del PDF coincide con la fórmula del Excel.

### Revisión en Windows (20/12/2026)
Probado con el build portable de `main` en el PC de desarrollo (control de la app en segundo plano) y con el CI de Windows.
- Funciona: la app abre, reproduce el vídeo, la pestaña Temporada y el panel Dibujar (captura del fotograma y herramientas).
- Corregido: las pestañas cambian de sección al quedar marcadas, no solo con el clic (teclado, lectores de pantalla, automatización).
- Corregido: la sección Temporada sin temporadas explica dónde rellenarla, y «Exportar Excel» se desactiva si no hay partidos. Antes el aviso no se calculaba y la pantalla salía vacía.
- Nuevo: competición y temporada se pueden editar en un proyecto ya creado (Proyectos → partido seleccionado). Antes solo al crearlo, y los partidos existentes no podían entrar en Temporada.
- Corregido: el panel «Proyecto» decía «Abra un proyecto…» con el proyecto abierto. Ahora muestra la ficha del partido (vídeo, fecha, parte, competición, temporada).
- Corregido: la barra del marcador se cortaba con la ventana estrecha («Reanuda aquí» no se veía). Ahora los botones pasan a una segunda línea.
- Corregido: el PDF fallaba al renderizar («Courier New cannot be resolved»). PDFsharp 6.2 en su build Core no usa las fuentes de Windows si no se activa `UseWindowsFontsUnderWindows`. Se usan las fuentes instaladas en Windows; no se redistribuye ninguna.
- Corregido: la lista de Proyectos y la portada del Excel de estadísticas mostraban la fecha en UTC (un día antes en España para partidos a medianoche). Ahora en hora local, igual que la ficha y Temporada.
- Sin verificar todavía: trazos del dibujo con el ratón, guardar el PDF/Excel desde la app y la miniatura del reloj (el proyecto de prueba no tenía marcador configurado).

### Dibujo sobre el fotograma (rama limpieza-tecnica)
- Botón **Dibujar** en la barra del vídeo: captura el fotograma del instante actual y permite dibujar flechas, líneas, círculos y textos (arrastrar para dibujar; deshacer y borrar).
- **Guardar en este instante** guarda el dibujo en el partido (`Project.FrameSketches`, ordenado por tiempo). La lista «Guardados en el partido» vuelve a abrir cada dibujo. **Exportar PNG** guarda el fotograma con los dibujos.
- Límite: el vídeo se reproduce en una ventana nativa que queda por encima de la interfaz, así que no se puede dibujar en directo sobre la reproducción. Se dibuja sobre una captura congelada. Los dibujos no se incrustan todavía en los vídeos exportados.
- Los dibujos son nuevos (`FrameSketch`); no se leen ni escriben en el formato de dibujos de Programa A (`FrameDrawing`).
- Pruebas: renderizado (línea, flecha, círculo, texto, PNG, original intacto) y flujo del ViewModel (abrir, añadir, deshacer, guardar, cargar, texto obligatorio).
- Pendiente de verificar en Windows: la captura del fotograma y el panel de dibujo.

### Estadísticas de temporada y PDF (rama limpieza-tecnica)
- Nueva sección **Temporada** (Ctrl+6): elige la temporada (campo Temporada de cada partido) y suma sus partidos: resultado y eventos por partido, categorías y jugadores. Exporta a Excel (hojas Partidos, Categorías y Jugadores).
- Los jugadores se calculan con las mismas reglas que la pestaña Estadísticas de cada partido. Las categorías se leen del calendario de eventos del partido, así que las personalizadas también cuentan.
- Estadísticas → **Exportar PDF**: informe con resumen, categorías y jugadores (PDFsharp-MigraDoc 6.2.4, MIT).
- Pendiente de verificar en Windows: el renderizado del PDF y el aspecto de la sección Temporada.

### QA de la rama limpieza-tecnica (17/12/2026)
- Suites completas en verde: GStreamer 34 pasan (1 omitida), Core 161 (1 omitida), App 92 (8 omitidas), Domain 0 (2 omitidas).
- Omitidas por entorno: sin vídeo de muestra (`AM_SAMPLE_VIDEO`), sin muestra `muestra.rgb.gz`, sin GStreamer o sin fixtures `futsal.lct`/`FUTSAL.ltt`. Se ejecutan en el PC de desarrollo con esas variables.
- Omitidas con `FIXME` (sin cobertura, no se ha tocado): `TestStorage` (Tests/DB) y `TestCross` (Drawables).

### Marcador: miniatura del reloj y «Reanuda aquí» (rama limpieza-tecnica)
- Al confirmar la zona del marcador se guarda un recorte ampliado del reloj con el proyecto (`ScoreboardInfo.CropPng`). La zona Marcador lo muestra junto al botón «Marcador…» para comprobar que es el reloj correcto.
- Botón «Reanuda aquí»: si el reloj vuelve a contar en un fotograma distinto al detectado, se pone el vídeo en ese punto y se añaden los cambios de segundo que faltan (no se inventan los que no hay). Solo actúa dentro de una parada con cambios medidos.
- Limitación conocida: el detector automático puede llegar tarde (unos 1,5 s) al reanudar tras una parada en marcadores con poco contraste, como el partido de muestra «clip A». En ese caso, usar «Reanuda aquí». La detección automática no se ha ajustado a un solo vídeo.
- Pruebas: tamaño y nulos del recorte, miniatura que no se redecodifica, corrección de reanudación y comando del ViewModel.
- Pendiente de verificar en Windows: el aspecto de la miniatura y el botón «Reanuda aquí» en la barra.

### Limpieza técnica (rama limpieza-tecnica)
- Fijados los paquetes `Avalonia*` a 11.3.23: `Avalonia 11.3.24` depende de `Avalonia.Remote.Protocol 11.3.24`, que no existe en NuGet (la última es 11.3.23). Con esto desaparece la advertencia NU1603.
- `Native.cs`: eliminado el fallback a la instalación de Programa B (`C:\Program Files\LongoMatch Video Analysis`). Las rutas de GStreamer que quedan son las variables de entorno, `AppData\Local\Programs\gstreamer` y la carpeta junto al ejecutable.
- `AnalizadorMatch.sln`: las rutas de los proyectos de pruebas usaban `tests\`, pero la carpeta del repositorio es `Tests\`. En Windows no hay diferencia, pero en Linux o en CI el build fallaba.
- Pendiente: los dos `longomatch.mo` no se han eliminado. La app los usa en `AppServices.cs` (`Catalog.GetString`) y los textos de origen son en inglés (p. ej. «Default dashboard»), así que quitarlos cambiaría la interfaz. Y la prueba `TestProgramACompatibility` usa el catálogo de Programa A como fixture.
- Las 21 pruebas «Not implemented» de `AnalizadorMatch.Core.Tests` son métodos vacíos con `[Ignore]`, no funciones sin implementar. Varios métodos existen y se usan (`ConsolidateDescription` en `ProjectStore`, `EventTaggedTeam` en `EventTypeStats`, `GetScore`/`UpdateScore` en `Project`). Están sin cobertura.

### Exportación de vídeo en Windows
- Corregido el cierre inesperado (`AccessViolationException`) al exportar: la sonda de GStreamer leía el búfer con el diseño de memoria de Linux (`gulong` de 64 bits; en Windows es de 32).
- Corregida la cámara lenta/rápida: el vídeo quedaba a menos fotogramas por segundo (a 0,5× faltaba la mitad en ese tramo). Ahora la salida mantiene los 25 fps.

### Reloj: inicio de cada parte e iconos de ±5 s
- Al empezar una parte, los primeros cambios del reloj (20:00→19:59 y, en marcadores de vídeo, 19:59→19:58: un solo trazo) a veces no se detectaban y la app iba 2 s por detrás (19:57 en la app con 19:55 en pantalla). Ahora, tras una espera larga (≥2 min), se buscan hacia atrás los cambios a 1 s exacto del primero detectado, comparándolos con el ruido de alrededor, y solo se aceptan si se llega a 20:00→19:59 (cambian también los minutos). Las reanudaciones tras paradas y los extractos a mitad de parte no cambian. Partido largo: resultados idénticos.
- Botones de retroceder y avanzar 5 s con flecha circular y un «5».

### Instalador de Windows y marcador LED blanco
- Instalador `AnalizadorMatch-<versión>-setup-win64.exe` (NSIS; se genera con `installer/build.sh`): instala en Archivos de programa, accesos en el menú Inicio y el escritorio, desinstalador en «Aplicaciones». Si falta GStreamer, ofrece descargar el instalador oficial (1.28.9, solo runtime) e instalarlo; si no se puede, avisa con el enlace. Al desinstalar se conservan los proyectos y GStreamer.
- Marcador LED blanco y borroso: si la zona amplia del reloj no muestra cambios cada segundo, se verifica solo la zona de los segundos. Un cambio tenue pero aislado cuenta, y un segundo sin detectar ya no corta el tramo. Sin cambios en el partido largo (los mismos 1.200 cambios y las mismas 98 paradas).
- Corregido: el índice de proyectos no se podía volver a leer (tipo no permitido): se reconstruía y se hacía copia de seguridad en cada arranque.

### Código heredado: almacenamiento propio (pasos 1 y 2 del inventario)
- Eliminado LongoMatch.Drawing (unas 9.500 líneas heredadas que la app no usaba).
- Eliminado LongoMatch.Services y sus pruebas: proyectos y plantillas se guardan ahora con código propio (`Storage/ProjectStore`, `Storage/TemplateStore`).
- Formato en disco compatible: misma carpeta `db/Principal.ldb`, un fichero por proyecto con su id, plantillas `.lct`/`.ltt` en `templates/analysis` y `templates/teams`. El índice antiguo se ignora y se reconstruye a partir de los proyectos (`indice.json`).
- El proyecto se guarda en un temporal y luego sustituye al anterior: un fallo a mitad ya no deja el fichero a medias.
- Copia de seguridad de la carpeta cada 5 días, como antes.

### Ajustes tras las pruebas
- Lectura del vídeo por tramos seguidos (sin buscar cada fotograma): el análisis del marcador es mucho más rápido en vídeos largos.
- Con marcador leído del vídeo, el reloj arranca en 20:00 y baja cuando el reloj del pabellón empieza a correr (respeta las paradas).
- Barra del marcador: faltas del visitante junto al resultado y el tiempo a la derecha.
- Botones de ±5 s (Mayús+←/→).
- Corregido: tras pulsar un evento, la barra espaciadora volvía a crearlo (el botón conservaba el foco).

### Marcador físico del vídeo
- Al abrir un vídeo sin marcador configurado se busca el reloj automáticamente (zona que cambia una vez por segundo, sin OCR; se ignora el sello de fecha/hora de la cámara), con pantalla de progreso.
- Si lo encuentra: se muestra el fotograma con la zona y una ampliación para confirmar. Si no: se pide dibujar la zona con el ratón. En ambos casos hay «Partido sin crono».
- Tras confirmar se recorre el vídeo y se marcan las paradas del reloj (Timer «Reloj parado», nodos «auto»; se reemplazan al reanalizar y se conservan las manuales). Botón «Marcador…» en la barra para repetirlo.
- El resultado se guarda en `Project.Scoreboard` (campo nuevo, compatible con proyectos anteriores).

## [Sin publicar] — rama `desarrollo`

### Fase 3 (en curso): interfaz Avalonia
#### Bloque 2 — gestor de proyectos
- Datos en `Documentos/AnalizadorMatch` (base de datos en formato FileDB del Programa A, plantillas
  y preferencias).
- Pantalla Proyectos: lista, abrir (doble clic), eliminar con confirmación y nuevo proyecto a partir
  de un vídeo (análisis con GStreamer, panel y equipos de plantilla, competición, temporada y fecha).
  Al crearlo o abrirlo pasa a Análisis con el título del partido.
- Textos del núcleo en español con el catálogo gettext del Programa A.
- 5 pruebas nuevas (base de datos real en disco, interfaz sin pantalla).

#### Bloque 1 — estructura, tema y ventana principal
- Nuevo proyecto `src/AnalizadorMatch.App` (Avalonia 11.3, MVVM con CommunityToolkit.Mvvm).
- Tema «Professional Graphite» (`Theme/Graphite.axaml`): tokens de diseño centralizados (colores,
  tipografía Inter + monoespaciada, radio 3 px, bordes 1 px, espaciado de 4 px) y estilos de botones,
  botones de icono, pestañas, paneles, separadores y tooltips con estados hover/active/focus/disabled.
- Iconos Lucide (ISC) incluidos en la aplicación, monocromos, sin dependencia de internet.
- Ventana principal: barra superior compacta con navegación (Ctrl+1…5), espacio de análisis con
  paneles redimensionables y plegables (F1, F3, F4) que recuerdan su tamaño, reproductor central
  con fondo #101010, línea temporal inferior y barra de estado. Sin proyecto abierto no muestra datos
  ficticios y Exportar/Renderizar quedan deshabilitados.
- Una sola versión de SkiaSharp nativa (3.119) en toda la solución.
- 5 pruebas de interfaz sin pantalla (Avalonia.Headless) + captura en `docs/desarrollo/diseno/`.

### Fase 2 (completada, alcance reducido): motor multimedia GStreamer 1.x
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
- **Renderizador de listas de reproducción y conversor** (`GstVideoEditor`, implementa `IVideoEditor`
  e `IVideoConverter`): clips con velocidad (cámara lenta/rápida), región de interés (zoom), títulos
  e imágenes fijas (dibujos); MP4/H.264+AAC, Matroska y WebM/VP8+Vorbis. Cada segmento se codifica
  en un fragmento y se concatenan sin recodificar el vídeo; el audio se codifica una sola vez.
  Audio y vídeo quedan sincronizados (≤ 40 ms tras 12 clips con velocidades mezcladas), porque el
  silencio de los clips sin audio se mide sobre la duración real de su vídeo.
- Seguridad: títulos y rutas nunca se insertan en la descripción del pipeline (se asignan como
  propiedades); probado con un título malicioso.
- Diagnóstico: `AM_DEBUG_PIPELINE=1` muestra los pipelines; `AM_KEEP_TEMP=1` conserva los fragmentos.
- **Remultiplexor** (`GstRemuxer`): cambia el contenedor sin recodificar (MPEG-TS/PS, FLV, ASF →
  Matroska) para tener búsquedas precisas, como el original. Probado con un MPEG-TS de videocámara.
- **`MultimediaToolkit`**: punto de entrada para los servicios (reproductor, renderizador, conversor,
  capturador de fotogramas, descubridor, remultiplexor). La captura en directo y el multicámara
  lanzan `NotSupportedException` explícita hasta la fase 4 (no se finge que funcionan).
- Fase 2 reducida por decisión del usuario: la captura en directo y el multicámara pasan a la fase 4.
- Total del proyecto: 256 pruebas superadas, 0 fallos (22 omitidas: 21 heredadas + 1 opcional).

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
  `desarrollo`, diagnóstico y plan (`docs/desarrollo/01-ANALISIS-Y-PLAN.md`).

## Fase 3 (bloque 4a): editores de paneles y equipos
- Paneles: lista de plantillas (crear, duplicar, eliminar con confirmación); edición de categorías: nombre, color, tecla (⇧ opcional), segundos antes/después; validación de teclas repetidas, colores y nombres.
- Equipos: nombre del equipo y jugadores (dorsal, nombre, apellidos, posición); dorsales repetidos se rechazan.
- Las plantillas del sistema (Fútbol sala, por defecto) son de solo lectura: se duplican para modificarlas.
- Corregido (heredado del Programa A): al duplicar una plantilla la copia recibía un ID vacío y las copias se pisaban entre sí.
- Pendiente: fotos de jugadores y escudo.

## Fase 3 (bloque 4b): estadísticas y acciones de juego
- Estadísticas del proyecto: por categoría, nº de eventos con barra, %, tiempo total y duración media; resumen de juego (tiros y % a puerta, goles, pérdidas y recuperaciones); exportar a CSV (Excel).
- Plantilla Fútbol sala: nuevas categorías Pérdida (P), Recuperación (R), Tiro (A), Tiro a puerta (D), Gol a favor (G), Gol en contra (⇧G).

## Fase 3 (cierre)
- Deshacer/rehacer (Ctrl+Z / Ctrl+Y) de crear, mover/redimensionar y borrar eventos.
- Guardado automático: cada cambio (etiquetar, editar, borrar, jugadores, partes) se guarda al momento.
- Jugadores en los eventos (local/visitante) y partes del partido; dorsales en la línea temporal.
- Estadísticas por parte y por jugador; exportación a Excel (5 hojas) y CSV.
- Búsqueda global (Ctrl+K): eventos por categoría, dorsal, jugador o parte, secciones y acciones; sin distinguir tildes.
- Preferencias (engranaje): pausar al etiquetar, seguir el cabezal, zoom inicial; se guardan en preferencias.json.
- Retirados los botones «Exportar» y «Renderizar» de la barra superior hasta la fase 4 (no tenían función).

## Marcador del partido (base del minutaje)
- Zona «Marcador» sobre el vídeo (fuera de la imagen): goles, reloj de juego, parte, faltas acumuladas de cada equipo (rojo desde la 5ª).
- Reloj de partido sincronizado con el vídeo; botón «Parar/Reanudar reloj» (Ctrl+P) marca paradas (Project.Timers «Reloj parado») y el reloj las descuenta (tiempo efectivo). Sin marcar paradas = tiempo corrido (partidos sin crono).
- Pendiente: detección automática del marcador físico (ver CLAUDE.md).

## Reloj del marcador: lectura nativa a 10 Hz (fase 2 del plan del reloj)
- Lectura de la zona del reloj a resolución original con `videocrop` en GStreamer (con PTS real) y detector de cambios de segundo de `ClockReader` (a 10 Hz, error típico < 0,1 s).
- `ScanClockNative` obtiene inicio del partido y paradas; la configuración del marcador lo usa cuando el lector lo permite y conserva el método anterior en el resto de casos.
- Con el vídeo de prueba largo el inicio sale a ~100,9–101,8 s (reloj real 101,4 s).
- Pendiente: lectura de dígitos, ajuste automático del rectángulo, modelo temporal de partido completo, confianza en la interfaz, propuestas de goles y faltas.

## Reloj del marcador: precisión en partidos completos
- Se aceptan las reanudaciones cortas del reloj (1–2 s entre dos paradas), que el detector descartaba.
- El recuento se ancla leyendo los dígitos MM:SS al inicio de cada tramo (solo ±20 s alrededor del valor esperado); por debajo de 10:00 no se exige el cero inicial.
- La zona encontrada automáticamente se ajusta sola a los dígitos del tiempo.
- Pipeline de recorte con `videoconvert` previo (más compatible con decodificadores por hardware) y registro `reloj.log` en la carpeta de datos de la app.
- Con el partido del usuario (47 min): 21 puntos de control, 15 exactos y el resto con 1–2 s pasajeros (antes hasta 8 s acumulados).
- Pendiente: último minuto (el marcador pasa a segundos y décimas) y descanso/2ª parte.

## Reloj del marcador: último minuto y fin de la parte
- En el último minuto (el marcador muestra segundos y décimas) se mide el tiempo en marcha por la cifra de las décimas.
- La parte termina en 0:00 y el reloj del descanso ya no cuenta; la 2ª parte se detecta cuando el marcador vuelve a leerse en 20:00 y baja (`ScoreboardInfo.PeriodStarts`).
- Validado con el partido del usuario: 12 puntos de control entre 15:06 y 0:02 coinciden con el marcador real.
- Sin vídeo de una 2ª parte para probar su detección automática.

## Reloj del marcador: último minuto en décimas (SS.d), aportación de Astra revisada
- Por debajo de 1:00 la app muestra 59.9 → 00.0 como el marcador. Se guardan los tramos en marcha del último minuto (`ScoreboardInfo.LastMinutes`), así que al reproducir, retroceder o saltar se calcula el valor exacto de ese instante.
- Lectura de 7 segmentos de las cifras SS.d para anclar los tramos; si no se puede verificar, la app muestra `--.-` en lugar de un valor falso.
- `TenthsDetector.cs` nuevo; pruebas `TestDecimas.cs` con una muestra real (`tests/.../data/muestra.rgb.gz`).
- Validado con el partido completo del usuario: 58.2, 54.1, 47.9, 41.1, 17.7 y 02.7 frente a 58.2, 54.1, 47.9, 41.1, 17.6 y 02.3 del marcador real; final verificado en 2577,7 s.

## Partidos de dos vídeos, minuto 0–40 y búsqueda del reloj
- Proyecto: «El vídeo es» (partido completo, solo 1ª parte, solo 2ª parte) y minutos por parte (20 por defecto; 15, 25…), al crear y en el panel «Partido del proyecto seleccionado».
- Partido: un proyecto se puede unir al de la otra parte. Las estadísticas y el Excel pueden mostrar el partido completo (casilla «Partido completo»).
- `MatchTime`: minuto de partido ascendente con segundos (1ª parte 00:00–20:00, 2ª 20:00–40:00) aunque el marcador cuente hacia atrás; se usa en el reloj, la búsqueda, las estadísticas por parte y la hoja Eventos del Excel (nueva columna «Vídeo»).
- Detector del reloj con duración de parte configurable.
- Búsqueda automática del reloj: suma la puntuación de la misma zona en las distintas ventanas y verifica los mejores candidatos leyéndolos a resolución nativa; si ninguno cambia cada segundo, pide dibujar la zona en vez de proponer una equivocada. Ahora encuentra el marcador verde de ejemplo.
- Correcciones: recortes de GStreamer siempre dentro del fotograma; los botones +/− de los campos numéricos no se quedan con el foco (la barra espaciadora no repite eventos).
- Pendiente: pantalla LED blanca.

## Análisis en el campo, alineaciones, fotos y escudos
- Jugadores por defecto «Jugador N».
- Zona del campo: minicampo de fútbol sala en el panel de etiquetado; un clic guarda dónde ocurrió el evento (`TimelineEvent.FieldPosition`, formato del Programa A). Etiqueta por tercio y banda.
- Mapa de calor en Estadísticas por categoría y jugador (también del partido completo), con recuento por tercio; columna «Zona» en la hoja Eventos.
- Alineaciones: modo «En pista» en el panel de jugadores para marcar quién entra o sale en la posición del vídeo (`SubstitutionEvent` del Programa A, con solo «entra» o solo «sale»). Estadísticas de minutos jugados (con el minuto de partido, sin contar las paradas), +/− de goles y quintetos; hojas «Minutos» y «Quintetos» en el Excel. Los cambios no aparecen como eventos en la línea temporal ni en las estadísticas de juego.
- Fotos de jugadores y escudo del equipo en el editor de equipos (reducidos a 256 px); escudos en el marcador y foto en la ayuda de cada dorsal.
- Corregido un bucle infinito al cambiar de proyecto (botones de opción enlazados en Estadísticas, sustituidos por un desplegable).

## Campo de parqué y ventana grande para la zona
- El campo se dibuja como parqué (tablas de madera, líneas blancas), dibujo propio sin imágenes de terceros.
- Al etiquetar se abre un campo grande para marcar dónde ha ocurrido; se cierra al elegir, con «Sin zona» o Esc. Si el vídeo estaba en marcha, se pausa mientras se elige y sigue después. El minicampo del panel refleja la zona y, al pulsarlo, abre el campo grande. Se puede desactivar («Pedir la zona del campo al etiquetar» en los ajustes o en la propia ventana). No se pide para «Reloj parado».
- Las casillas tampoco se quedan con el foco (la barra espaciadora sigue controlando el vídeo).

## Sentido de ataque por parte
- La ventana del campo pregunta hacia dónde ataca el equipo local en cada parte (← Izquierda / Derecha →); en la otra parte se invierte solo, también si el vídeo es del partido entero. Se puede corregir en cualquier momento: las zonas ya marcadas en esa parte se giran.
- Las zonas se marcan tal como se ven en el vídeo y se guardan normalizadas hacia la portería rival (`ProjectDescription.AttackRight`), así el mapa de calor junta las dos partes.
- Los botones de alternar tampoco se quedan con el foco.

## Mapa de todos los registros, eventos de campo y plantillas
- El minicampo y la ventana grande muestran todos los eventos con zona, cada uno con el color de su categoría; el evento actual, más grande.
- Solo se pide la zona en los eventos marcados como «de campo» (`AnalysisEventType.TagFieldPosition` del Programa A): balón parado, pérdidas, recuperaciones, tiros, goles, paradas y faltas. Paneles antiguos: se usa esa misma lista por nombre.
- Plantilla de fútbol sala: «Tiro a puerta rival» (B) y «Parada de tiro a puerta» (N); las defensas de banda, córner y falta, antes de las ABP ofensivas.
- Editor de paneles: columna «Campo»; «Añadir evento predefinido…» con los eventos de fútbol sala listos (color, tecla y campo); una categoría propia pregunta «¿Campo? Sí / No» y no se guarda sin responder.
- Estadísticas: mapa con leyenda, puntos o manchas de calor, y «Exportar imagen…» (PNG grande con leyenda).
