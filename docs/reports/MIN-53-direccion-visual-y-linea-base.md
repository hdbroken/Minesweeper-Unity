# MIN-53 · Dirección visual y línea base

## Revisión y propiedad

Producción en ee707a9bf97120d92ef71731f4daf7f0db27ec75, Unity 6000.3.5f2, URP 2D, uGUI y TMP. La revisión del tablero activo llegó a MIN-62. MIN-54 cubre superficies y decoraciones, MIN-55 kit/menú/pausa, MIN-56 New Game, MIN-57 paneles secundarios y resultados, MIN-58 los tres temas actuales, MIN-59 Frozen, MIN-60 Volcano y Underwater, MIN-61 Desert, Crystal Cave y Ancient Ruins, y MIN-62 QA y entrega. MIN-36–40 cubren la arquitectura y el ensayo previo. Se revisó el solapamiento y se conservaron los códigos ya asignados.

Fuentes revisadas: roadmap externo hasta MIN-27, [arquitectura y ensayo Aurora](../agents/visual-theme-architecture.md), [MIN-51](MIN-51-verificacion-historial-release.md), [MIN-52](MIN-52-checkpoints-unity-windows.md), [inventario de temas](../../Assets/GeneratedThemes/README.md) y código actual de las rutas. El roadmap aporta decisiones de guardado y pendientes de dispositivo físico. Tin2 aporta autoría en prefabs y escenas inspeccionables, conservación de GUID, fileID y overrides, separación de representación y comportamiento y comentarios XML en inglés ASCII para contratos o lógica significativa.

| Ruta | Contrato que conserva el rediseño | Activos serializados que requieren coordinación |
| --- | --- | --- |
| Main Menu | Continue reanuda la partida pendiente y New Game abre la configuración. Un reemplazo pide confirmación. La recuperación explícita y los errores de guardado siguen accesibles. | MainScene, ThemeCatalog y EditorBuildSettings. MainMenuView y MatchNavigation conectan las rutas. |
| New Game | Easy 9 × 9/10, Medium 12 × 12/25, Hard 16 × 16/55. Custom admite 6–16 filas y columnas y 1 mina hasta el piso del 30 % de celdas. Selector paginado, Start con configuración validada. | MainScene, ThemeCatalog. Conservar Beach 0, Forest 1 y Space 2 en guardados y preferencias. |
| Páginas secundarias | Ajustes de música y efectos con volumen, vibración, tema y dificultad, reset con confirmación. Statistics ofrece Totals, History y Records con filtros y estados vacíos o recuperables. Account invitada offline y Credits. | MainScene, StatisticsResultRow.prefab, font assets y materiales TMP. |
| Beach, Forest, Space | Reloj, minas y herramientas Reveal/Flag/Question. Primera apertura protegida, expansión de ceros y estados terminales. Opciones de cierre del panel, reinicio, ajustes y menú. Resultado con Play Again y retorno. Regreso al menú conserva la pendiente cuando corresponde. | Escenas en Assets/GeneratedThemes/Scenes. HUD, Cell, Board, Environment y GameSession por tema. PortraitCamera y EventSystem compartidos, prefabs base Cell, GameInitializer y GameTimerDriver. |

Reservar escenas, prefabs, metas cuando corresponda, catálogo y fuentes/texturas compartidas antes de editar. Inventariar referencias GUID/fileID, usos de autoría y overrides. Cada Board conserva 72 instancias authored y usa el pool para otros tamaños. El ensayo de Aurora comprobó el cuarto ID, paginado, preferencia, guardado, restauración silenciosa y sustitución de una tapa. Se retiraron sus recursos y configuración temporales.

Recursos candidatos a reutilización: atlas y manifiestos de GeneratedThemes/Sources, recortes activos ArtV2–ArtV4, suelo continuo Forest y materiales de receso, fondos, mascotas, iconos pala/bandera/reloj y decoraciones. Comprobar consumidores antes de seleccionar o retirar una revisión. Previews sirve para comparación. Conservar los originales y exportar piezas separadas.

## Guía de arte

Ilustración premium casual 2D de aventura. Materiales pintados, luz superior izquierda y fondo ambiental de profundidad suave. Panel azul carbón, bisel cálido fino y texto marfil. Oro luminoso para selección y foco primario, verde para inicio y rojo para peligro. Bajar contraste del entorno detrás de cifras e iconos. Prioridad visual de número o marca, estado de la celda, herramienta activa y decoración.

| Referencia inspeccionada | Aplicación |
| --- | --- |
| Menú entre montañas | Título con ilustración, Continue con resumen si hay pendiente, New Game como acción disponible, y rejilla secundaria de Statistics, Settings, Account y Credits. |
| Configuración en tierras místicas | Presets legibles en tarjetas, Custom visible cuando se selecciona, tema con nombre e imagen, Start visible con estado de validación. Usar cifras reales del juego. La opción Random dibujada queda bajo el alcance de MIN-56. |
| Pausa tropical | Velo sobre tablero y panel con Resume, Restart, Settings y Main Menu. Bloquear entrada al tablero con el panel abierto y verificar conducta del reloj. |
| Playa tropical | Arenisca cálida cubierta, arena clara plana al abrir. Conchas y estrellas discretas, mar y vegetación periféricos. |
| Bosque mágico | Cubierta de musgo sobre piedra, suelo de tierra/piedra mate, helechos, setas y raíces marginales. Herramientas actuales de pala, bandera y duda. Deshacer y zoom se ven en el dibujo y carecen de ruta actual. |
| Aurora helada | Hielo de aristas claras sobre nieve, suelo azul mate con grietas contenidas. Aurora y cristales en el fondo. Mantener libre la entrada en las esquinas del tablero denso. |

Se abrieron las seis PNG de Downloads/Buscaminas y se inspeccionó la hoja Logs/MIN-53/references.png. Bosque, hielo, playa y configuración son de 1024 × 1536. Menú y pausa son de 941 × 1672.

**Tablero y HUD.** Fila superior con navegación, reloj MM:SS, minas y opciones. Barra inferior con Reveal, Flag y Question en ese orden, signo, nombre y foco distinguible. Cubierta con volumen y junta fina, descubierto mate y continuo con vecinos. Vacío abierto definido por superficie. Números 1–8 con glifos distintos y contraste aun en escala de grises. Bandera, duda, mina, detonación y marca incorrecta combinan silueta y estado. El tablero terminal se lee bajo el resultado y queda protegido de entrada. Efectos breves de escala/alpha se limpian en reinicio, salida y restore.

**TMP e iconos.** Título robusto de fantasía, cuerpo sencillo y cifras tabulares en reloj y minas. Asignar font assets y materiales explícitos, registrar licencias y comprobar acentos, ñ, signos y todos los números de celda. Referencia inicial a 390 × 844: títulos 28–36, panel 22–26, botones 16–18 y texto secundario 13–15 unidades. Verificar glifos de Hard a escala efectiva. Iconos frontales, coherentes en trazo, relleno y aire. Botones con normal, pulsado, seleccionado, foco y deshabilitado distinguibles por forma y valor.

**Layout y 9-slice.** Comparar a 390 × 844 y conservar el encuadre vigente mientras se migra cada composición. Anclar HUD y acciones al área segura, reservar tablero flexible con celdas cuadradas y fondo con recorte proporcional. Probar vertical compacto y 960 × 600, permitir scroll con acción principal visible. Objetivo de 44 unidades en controles UI y prueba específica para celdas densas. Separar los adornos del cuerpo de panel 9-slice, fijar bordes fuera del radio y probar ancho mínimo/máximo y textos largos. PNG RGBA lossless con pivots y PPU coherentes, filtrado bilineal para arte pintado y bordes de Sprite Editor conservados por GUID/fileID. Empaquetar atlas por pantalla o tema previa medición de memoria y lotes.

## Herramientas y datos comprobados

| Verificación | Evidencia |
| --- | --- |
| Inspección y edición | Pillow abrió y compuso las seis imágenes. Se inspeccionó la hoja resultante y se conservaron los originales. |
| Generación y sprites | El generador integrado está disponible. El inventario de temas conserva fuentes, prompts y corte alfa ejecutado. MIN-40 verificó sustitución, importación y render de una tapa. |
| Unity y capturas | Unity CLI conectó con el Editor correcto y obtuvo cero errores de consola. Se capturó e inspeccionó PortraitCamera en Space a 390 × 844 en Logs/MIN-53/editor-capture.png. La captura de cámara cubre tablero y fondo. MIN-40 y MIN-51 conservan capturas de Players reales para evaluar el resto de la UI. |
| Tests y builds | MIN-51 ejecutó 189/189 y verificó Windows x64 Mono/D3D11 con identidad QA separada. MIN-52 verificó checkpoints y huellas de datos reales. El diff entre dfb79f0 y HEAD en Assets, Packages y ProjectSettings fue vacío. |
| Windows x64 Release | 167.684.704 bytes y 195 archivos del árbol Builds/MIN-51/Release. Sin compresión. Inventario por archivo en Logs/MIN-53/size.json. |
| Apertura de perfil Windows | MIN-52 diagnóstico reporta 20,647 ms con historia vacía y 393,975 ms para 100.000 filas. Es apertura de invitado separada de arranque visual y transición de escena. |

### Línea base de Windows Player

MIN-63 midió los mismos insumos de producción de ee707a9. El commit de la sonda agregó exclusivamente documentación y herramientas bajo docs. Release conserva el inventario de **195 archivos y 167.684.704 bytes**. La serie visual usa un Development Player aparte, Windows x64 Mono/D3D11, Unity 6000.3.5f2, calidad Ultra, VSync 1 y tres procesos visibles a 390 × 844. Cada proceso usó identidad QA propia, preferencias por defecto y tableros cerrados de 9 filas, 8 columnas y 10 minas. Las huellas del perfil real y las preferencias coincidieron antes y después de la serie final.

| Escena | Carga p50 (ms) | Texturas / bytes p50 | Proceso residente / privado (MiB p50) | Unity asignada / reservada / gráfica (MiB p50) | Draw calls / SetPass en reposo | Layout p50 (ms) |
| --- | --- | --- | --- | --- | --- | --- |
| MainScene | 1.226,771 | 87 / 13.426.355 | 366,11 / 583,77 | 160,40 / 306,08 / 15,01 | 5 / 4 | 0,010 |
| Beach | 100,928 | 109 / 22.813.901 | 401,09 / 639,53 | 160,83 / 310,08 / 23,96 | 180 / 8 | 0,011 |
| Forest | 90,605 | 111 / 59.847.093 | 421,61 / 698,45 | 161,27 / 310,08 / 59,27 | 181 / 10 | 0,011 |
| Space | 40,104 | 109 / 22.811.377 | 422,85 / 699,76 | 161,42 / 310,08 / 23,96 | 180 / 8 | 0,013 |

Carga mide hasta el primer fin de cuadro desde la inicialización previa a MainScene o desde la solicitud de la escena correspondiente. Layout mide 36 reconstrucciones forzadas de Canvas por escena. El arranque del pulso de mascota costó 7,741–9,978 ms en Beach, primera activación por proceso, y 0,014–0,019 ms en las escenas siguientes. Durante el pulso, las medianas de draw calls, SetPass y tiempo de cuadro coincidieron con reposo. El tiempo de cuadro se midió con VSync.

Overdraw se capturó con Renderer2D. Los 15 histogramas coincidieron con sus PNG. La calibración distinguió fondo, un sprite y dos sprites solapados. Los Canvas de cámara contribuyeron a la captura. El inventario no encontró raíces Screen Space Overlay activas en las cuatro escenas. El método, las muestras crudas y los paneles están en [MIN-63](min-63-windows-baseline.md), [JSON de resultados](min-63-windows-results.json) y [mosaico de overdraw](min-63-overdraw.png).

Para MIN-62, ejecutar desde el checkout `& ./docs/profiling/Run-WindowsBaseline.ps1 -Revision <SHA-final> -Repetitions 3` en el mismo equipo, con sesión gráfica y resolución equivalentes. Conservar la comparación Release por inventario sin compresión. Si cambia la implementación del pulso, identificar el efecto sucesor y registrar el cambio de estímulo. La matriz de QA visual de MIN-62 cubre además tableros densos, resoluciones adicionales y estados interactivos. La serie de rendimiento de referencia cubre las cuatro escenas y los estímulos descritos arriba.

## Evidencia de revisiones

Registrar tres revisiones por tema y pantalla en cada tarea propietaria. **Concepto** verifica composición, jerarquía y estados frente a referencias y rutas reales. **Asset** verifica fuentes, licencias, recortes, bordes y TMP. **En Unity** verifica visual, enlaces y comportamiento en la matriz de resoluciones. Cada aprobación cita revisión, artefacto, persona o agente que observó, resultado y correcciones. Usar revisión independiente cuando esté disponible. Tras tres intentos significativos sobre el mismo defecto, documentar hipótesis, prueba y resultado y cambiar el enfoque antes de iterar.

Aplicar a Main Menu y pausa (MIN-55), selección y configuración (MIN-56), Settings, Statistics, Account, Credits y resultados (MIN-57), Beach/Forest/Space (MIN-58), Frozen (MIN-59), Volcano/Underwater (MIN-60) y Desert/Crystal Cave/Ancient Ruins (MIN-61). MIN-62 comprueba cobertura. Se inspeccionaron las seis referencias y se ajustaron los presets y controles al contrato real. Se verificó en Scrum Studio que MIN-55–61 exigen las tres etapas en sus criterios de aceptación y que MIN-62 exige consolidarlas con las correcciones. Los registros de aprobación efectivos se completan con evidencia de cada entrega. MIN-53 revisó las referencias y la captura de la versión existente.
