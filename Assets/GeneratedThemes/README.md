# Temas por capas para Unity

## Catálogo de producción y décimo tema

El [catálogo](../Settings/ThemeCatalog.asset) habilita Beach (0), Forest (1), Space (2), Frozen (3), Volcano (4), Underwater (5), Desert (6), Crystal Cave (7) y Ancient Ruins (8). Las secciones históricas de esta guía describen la integración inicial de Beach, Forest y Space.

1. Usar [Frozen](../../docs/reports/MIN-59-frozen.md) como ejemplo. En Unity, guardar una escena para el nuevo tema y sus prefabs de celda, tablero, entorno, HUD y sesión. Conservar los enlaces entre las raíces, el estilo de celda, el origen del pool y las referencias de cámara, pausa, resultado y feedback. Verificar en el Inspector los overrides y que cada instancia utilice el prefab nuevo donde corresponda.
2. Importar por separado el fondo, las superficies, las marcas, la mina, la decoración y una miniatura de 128 × 256. La miniatura debe tener su propio PNG y sprite. Los selectores cargan los sprites enlazados en el catálogo, así que una referencia al fondo completo arrastraría esa textura al menú. Conservar el alfa, registrar fuentes, licencia y transformaciones, y revisar en Unity el pivote, PPU, filtro y recorte. Reutilizar los paneles seccionados y el material TMP cuando sean compatibles con el diseño.
3. Añadir la escena habilitada a los perfiles de build. En `ThemeCatalog`, agregar una entrada habilitada con ID **9**, rótulo, miniatura y SceneAsset. Unity guarda la ruta al validar el asset. Conservar los IDs 0–8 y evitar duplicados, ya que el catálogo excluye todas las entradas con un ID repetido. El orden de las entradas determina el recorrido del selector. La opción Random elige entre las entradas elegibles.
4. Con un perfil QA, verificar la décima tarjeta y Random en New Game y Settings, y probar Start, Pause, Continue, resultados y Play Again. Confirmar el mismo ID después de cerrar y volver a ejecutar, y que al regresar al menú se descargue la escena y se libere su pool. Revisar tablero cerrado, marcas, números, resultado y encuadre en vertical compacto y horizontal, incluido Custom 16 × 16 con 76 minas.

La [dirección visual](../../docs/reports/MIN-53-direccion-visual-y-linea-base.md#guía-de-arte) define los criterios de arte, importación, tipografía y capturas. El [roadmap](../../docs/roadmap.md) enlaza los informes por entrega.

Tres temas: Beach (playa), Forest (bosque), Space (ciencia ficción).

La revisión actual usa ArtV2: 18 PNG por tema, con cuatro superficies cubiertas, cuatro reveladas, mascota, bandera, reloj, engranaje, dos decoraciones, botón, pala, cabecera continua y fondo. Los originales permanecen en Art. Las nuevas superficies, cabeceras y fondos se generaron de nuevo a partir de la referencia del usuario mediante el generador integrado de imágenes. Atlas y prompts exactos: Sources/*-v2-atlas.png y Sources/prompts-v2.json. Son reconstrucciones visuales; no se garantiza identidad píxel por píxel con la referencia aplanada.

La corrección de profundidad sustituye las superficies reveladas por ArtV3/*/Floor0..3: suelos planos sin bisel elevado. Sources/RevealedFloors-depth-atlas.png y Sources/prompts-depth.json contienen el atlas y el prompt utilizado con el generador integrado.

## Recortes y profundidad

Se auditaron los 105 PNG anteriores y se encontraron 34 con bordes cortados o fragmentos de otras celdas. Los 96 sprites de los dos atlas por tema se volvieron a extraer desde sus fuentes siguiendo sus componentes alfa completos, conservando los GUID. También se extrajeron 12 suelos planos nuevos. La revisión final comprende 117 PNG: no quedan bordes opacos cortados; la ola conserva intencionalmente sus gotas separadas. Los fondos llegan al borde por diseño. Informes: Sources/sprite-audit-before.json, Sources/sprite-audit-after.json y Sources/sprite-cut-manifest.json. Galerías de los sprites revisados: Previews/CropAudit-*.png.

Para repetir la extracción: Tools > Minesweeper > Repair Theme Atlas Cuts, o ejecutar Sources/SplitAtlases.ps1 con el Editor abierto. SplitV2Assets.ps1 delega en esa misma herramienta; ya no se usan rectángulos de cuadrícula fijos. Los archivos fuente se leen del propio proyecto y las copias anteriores quedan en Logs/SpriteCutBackup.

Cada Cell.prefab tiene una capa RecessDepth preconstruida y el componente RevealedCellDepth. Los suelos abiertos se dibujan por debajo de las tapas cubiertas. El shader aplica pared oscura y sombra suave en los lados que limitan con una celda cubierta, con luz desde arriba a la izquierda y un borde iluminado muy fino en los lados opuestos. Cuando dos celdas contiguas están abiertas, desaparece la pared entre ellas. BoardView actualiza las máscaras de vecindad del cambio y sus cuatro vecinos, sin reconstruir objetos. Las variantes de suelo se igualan en brillo para que la zona abierta sea continua y no parezca un damero.

Las capturas actuales del efecto están en Previews/*-Depth.png. Los valores de ancho e intensidad de las sombras se pueden ajustar en Materials/BeachRecessDepth.mat, ForestRecessDepth.mat y SpaceRecessDepth.mat. Al abrir grupos de celdas, el suelo se actualiza en su tamaño definitivo y las juntas permanecen alineadas. La notificación de acción aceptada controla el pulso de escena.

Escenas jugables: Scenes/Beach.unity, Scenes/Forest.unity, Scenes/Space.unity. Abrir una escena y pulsar Play. Usan Board, GameController, BoardViewController, CellView, GameInitializer, TimerDriver y HudView del proyecto existente.

Hay 17 prefabs en Prefabs: cinco por tema (Cell, Board, Environment, HUD, GameSession) y dos compartidos (PortraitCamera, EventSystem). Las escenas tienen seis raíces conectadas a estos prefabs. Cell es una variante de Assets/Prefabs/Cell.prefab. Board contiene 72 instancias anidadas del prefab de celda, visibles en el Editor. GameSession contiene instancias de los prefabs originales GameInitializer y GameTimerDriver. Las referencias entre raíces se guardan como overrides de escena.

El fondo, HUD, botones, cámara y sesión están guardados en los prefabs; no hay un constructor de escenas en runtime. Cada celda separa superficie, símbolo, decoración y número TMP. El HUD usa uGUI, botones reales y TMP; no hay textos rasterizados ni TextMesh heredado en las escenas jugables. La cabecera es una barra continua con mascota e indicadores independientes. El reloj usa MM:SS. Pala selecciona revelar; bandera alterna revelar/marcar; engranaje abre opciones para reiniciar o cerrar. El tablero usa Collider2D y el flujo de entrada existente de CellView.

## Variantes del tablero

### Configuración de decoraciones

Los valores de decoración están serializados en **Assets/Settings/BoardDecorationSettings.asset**, clase **Assets/Scripts/Configuration/BoardDecorationSettings.cs**. Seleccionar ese asset en Project y cambiar en el Inspector:

- Decoration Percentage: 30 por defecto (0 a 100). Se asigna el número entero más cercano: 22 de 72 celdas o 36 de 120. Se calcula sobre el tablero inicial; revelar o marcar una celda oculta su decoración.
- Decoration Size: 0.6 por defecto, un 50% mayor que el 0.4 anterior. Es el lado más largo del sprite en unidades locales de celda; la escala del Transform depende del tamaño de su textura.
- Seed: distribución estable, independiente de las minas.

Este asset se comparte entre los tres temas. Está enlazado en BoardView y en GameSession/GameInitializer, junto a las configuraciones de filas, columnas y minas que ya existían. Para ver cambios en una partida, reiniciarla. Para actualizar la cuadrícula guardada en edición, usar el menú de contexto **BoardView > Refresh Decorations** y guardar/aplicar el prefab según corresponda.

Se conserva la proporción de cada sprite y su desplazamiento siempre que quepa. Si el tamaño lo requiere, la posición se ajusta para dejar un margen interior del 4%; no se permite que la decoración salga de la celda.

La configuración inicial es 8 columnas, 9 filas y 10 minas. En la instancia GameSession/GameInitializer se pueden cambiar Columns, Rows y Mines desde el Inspector. También se puede llamar GameInitializer.ConfigureBoard(columns, rows, mines) y después AuthoredGameSession.RestartGame(). Debe quedar al menos una celda libre y las dimensiones deben ser positivas.

Si el tamaño coincide con la cuadrícula guardada, se reutilizan las celdas existentes. Para otros tamaños, PrefabBoardCellSource usa el CellViewPool existente y crea únicamente instancias del prefab de celda de ese tema. El tablero se centra y ajusta dentro de un área de 8.07 por 9.08 unidades, sin desplazar el HUD. Reiniciar con el mismo tamaño reutiliza los objetos. El pool mantiene capacidad para los tamaños visitados durante esa sesión. Las superficies y decoraciones se eligen por coordenadas con una semilla visual estable, tanto en Editor como en runtime; se conservan al reiniciar y no dependen de dónde estén las minas.

## Resoluciones y animaciones

La composición de referencia usa 512x1024 (1:2). ResponsiveGamePanel ajusta el panel completo al área segura y sincroniza la cámara ortográfica con el HUD. El Canvas usa Scale With Screen Size / Expand y un DesignPanel con proporción fija: no se estiran casillas, mascotas ni letras al cambiar la resolución. El fondo cubre el viewport independientemente. Se normalizan también áreas seguras reportadas a resolución nativa por Device Simulator.

DOTween gratuito 1.3.045 está en Assets/Plugins/Demigiant/DOTween, descargado de https://dotween.demigiant.com/download.php. LayeredCellPresentation muestra los números y anima la colocación de marcas con sprite. MatchVisualFeedback puede aplicar un solo pulso a la mascota por acción aceptada, con prioridad para el resultado. TweenButtonFeedback responde a pulsar, soltar y salir. TweenPanelEntrance hace aparecer el menú. Los componentes cancelan sus tweens al desactivarse.

Para cambiar también la vista previa guardada: ajustar Authored Columns/Rows en BoardView y usar su menú de contexto Bake Preview Grid. Aplicar el cambio al prefab o guardar la escena según corresponda. Esta herramienta es exclusivamente de Editor.

## Responsabilidades

Board y GameController conservan las reglas. BoardView solo vincula coordenadas, modelos y eventos. IBoardCellSource/PrefabBoardCellSource separan obtención y disposición de celdas. CellView conserva la entrada y delega el dibujo a la estrategia abstracta CellPresentation; LayeredCellPresentation implementa los temas sin modificar el modelo. AuthoredGameSession es el punto de composición, reinicio y resultado. GameInitializer y GameController liberan las suscripciones de la partida anterior.

Se aplican separación de responsabilidades, Strategy, composición de prefabs y el pool existente. La vista depende del contrato IBoardCellSource y de la abstracción CellPresentation. No se duplican las reglas para cada tema.

## Verificación

Las tres escenas se probaron mediante Unity CLI en el Editor 6000.3.5f2: bandera/interrogación/desmarcar, contador, revelar mediante la entrada de CellView, botones y opciones, reinicio sin recrear celdas, derrota, detención del reloj, variante 10x12 con 20 minas y reutilización del pool. También se comprobó victoria en bosque y validación de tamaños imposibles y tableros de una columna. No hubo errores en la consola durante la verificación. Se verificó que Play avanzaba de frames.

Previews/*-V2*.png son las capturas de la revisión actual. Los PNG *-Prefabs.png y los que no tienen sufijo corresponden a revisiones anteriores. Se comprobaron cuatro superficies distintas por tablero, textos TMP y tweens DOTween activos, además de los límites del panel y del tablero en Game View a 512x1024, 1080x1920, 1080x2340, 1536x2048 y 1920x1080.

Los fondos son una única capa de entorno por tema; los elementos de juego y decoraciones son capas independientes. No son archivos PSD ni capas reconstruidas del interior del fondo. No se modificaron las escenas originales ni la lista de Build Settings durante esta integración.

## Tierra continua y herramientas independientes (27/10/2026)

Forest/Board.prefab contiene una capa Ground persistente debajo de las tapas de césped. GroundBoardSurface adapta la superficie a las dimensiones del tablero; no construye objetos. El material Materials/ForestBoardGround.mat permite ajustar Earth color, Grain strength y Cell crease strength en el Inspector. La textura conserva el grano del suelo y RevealedCellDepth aporta sombras junto a las tapas vecinas. Las marcas conservan la tapa cubierta: bandera y duda se dibujan encima sin exponer la tierra ni activar las sombras de celda revelada.

Los tres HUD.prefab contienen Pala, Bandera y Duda como herramientas separadas. ModeButtonState controla borde, indicador, icono y rótulo de selección. La tuerca está en DesignPanel/Options, arriba a la izquierda. El signo de interrogación usa TextMeshPro. La bandera alterna exclusivamente Flag/Empty; Duda alterna Question/Empty. Elegir una herramienta repetidamente no cambia de modo. Colocar una marca diferente reemplaza la anterior y actualiza el contador de banderas.

La configuración de decoración sigue en Assets/Settings/BoardDecorationSettings.asset: Decoration Percentage = 30 y Decoration Size = 0.6. Se verificaron las cuotas, límites de sprites, reutilización en reinicio y variante 10x12. Las capturas Forest-Earth-Tools.png y Forest-Question-Selected.png muestran esta revisión en Play Mode. Se comprobaron límites de las cuatro herramientas dentro del área segura a 512x1024 y 1920x1080.


## Uniones con relieve y marcas sobre césped

BoardGround.shader dibuja juntas hundidas, esquinas redondeadas y biseles iluminados desde arriba a la izquierda. La capa de suelo sigue siendo continua; las juntas ya no son líneas planas. Ajustar Joint width, Joint corner radius, Earth edge width y Earth edge relief en Materials/ForestBoardGround.mat. El relieve se adapta a las dimensiones del tablero mediante el GridCount existente.

Verificación en Play Mode: se alternaron Flag/Question/Flag/Question comprobando que permanecieran el mismo sprite cubierto, el renderer habilitado, la celda sin revelar, la iluminación de receso deshabilitada y las marcas por encima del césped. El revelado real sigue quitando la tapa y mostrando el receso. También pasaron los controles y contadores independientes. Preview actual: Previews/Forest-Raised-Joints.png; las capturas anteriores conservan la apariencia previa.


## Seis sprites aprobados y fila inferior adaptable

Los seis sprites de bosque aprobados están en Assets/GeneratedThemes/ArtV4/Forest/: CoveredLight, CoveredDark y CoveredMedium son todo césped; Bottom01, Bottom02 y Bottom03 tienen la franja de tierra con esquinas curvas. En Prefabs/Forest/Cell.prefab, Covered Variants contiene los tres primeros y Bottom Covered Variants los tres inferiores.

BoardView calcula isBottomRow con row == rows - 1 cada vez que genera o reutiliza el tablero. No depende de 8x9 ni de valores guardados en la vista previa. CellView transmite el contexto a CellPresentation, y LayeredCellPresentation escoge la familia adecuada. La herramienta Bake Preview Grid aplica la misma regla en Editor. Las variantes inferiores se distribuyen en grupos barajados para mostrar las tres cuando hay al menos tres columnas.

Verificación en Play Mode: 8x9, 10x12, 12x10, 4x7, 1x13, 13x1, 1x1 y retorno a 8x9. Se comprobó que la fila con tierra fuese físicamente la más baja, sus cantidades, las tres variantes en tableros suficientemente anchos, la reutilización del pool, el 30% de decoraciones y las marcas sin revelar celdas. Informe: Sources/forest-six-sprites-validation.json. Captura actual: Previews/Forest-Six-Sprites.png.

Se eliminaron los cinco sprites cubiertos anteriores sin referencias: Art/Forest/TileCovered y ArtV2/Forest/Covered0..3, incluidos sus .meta. Sources/forest-retired-grass.json registra sus rutas y GUID. Repair Theme Atlas Cuts omite estos recortes retirados para que no reaparezcan. Los atlas fuente se conservan como procedencia de los otros assets. Las propuestas y prompts originales permanecen fuera de Assets, en ArtReview/ForestGrass-SixPack.

## Agregar un tema o reemplazar arte

1. En Unity, duplicar una composición temática en una escena nueva. Conservar las referencias de cámara, área segura y EventSystem. Enlazar en el Inspector BoardView, GameInitializer, AuthoredGameSession, reloj y HUD de la escena. Para el fondo, sustituir el sprite del renderer enlazado a ResponsiveGamePanel y comparar su encuadre en vertical y horizontal.
2. Crear o duplicar un CellStyle y enlazarlo a LayeredCellPresentation en el prefab Cell. Asignar las cubiertas, el suelo revelado y sus variantes, la bandera y la mina. Revisar la paleta numérica en orden de 1 a 8, el TMP Font Asset, el material TMP y los materiales compartidos de los renderers. Usar los pivotes y la escala del prefab como referencia. El sprite de duda, la decoración, las variantes de última fila y el pulso de mascota son opcionales. La duda usa el signo `?` de TMP si falta su sprite.
3. Asignar el prefab Cell al BoardView y comprobar que las celdas guardadas referencien el estilo correspondiente. Para cambiar el estilo compartido, editar el asset CellStyle y revisar el tablero guardado y una partida Custom que use el pool. Mantener separados el suelo continuo, el receso y la distribución decorativa cuando la composición los use.
4. En Scene Feedback, asignar el AudioSource de música en bucle, el AudioSource de efectos y los clips por acción y resultado que tenga el tema. Los clips ausentes se omiten. Si se usa MatchVisualFeedback, enlazar la mascota guardada y ajustar amplitudes y duración en el Inspector.
5. Habilitar la escena en la configuración de build. En [ThemeCatalog](../Settings/ThemeCatalog.asset), añadir la entrada con SceneAsset, rótulo y un ID entero no negativo y único. El orden del catálogo determina el de los selectores. Beach, Forest y Space reservan 0, 1 y 2. Mantener el ID al cambiar nombre, orden, recursos o ruta. Después de mover una escena, guardar su entrada para actualizar la ruta de build. Para retirar temporalmente un tema, deshabilitar su entrada y conservar su ID reservado. Continue conserva las partidas de un tema ausente mientras su entrada y destino estén fuera de servicio.
6. En un perfil de prueba, comprobar descubrimiento en New Game y Settings, inicio, guardado, reapertura y Continue con el mismo ID. Al reemplazar arte, revisar las referencias y su importación en Unity antes de editar el origen o retirar recursos compartidos. Comparar en render números, marcas, minas, fondo, encuadre, audio y resultado. Verificar también la selección vacía, los destinos ausentes y la navegación de vuelta al menú.

La [prueba de un cuarto tema](../../docs/agents/visual-theme-architecture.md#cuarto-tema-y-verificación-windows--min-40) documenta el recorrido reversible y la verificación posterior de los tres temas de producción.

### Revisar un tema antes de publicarlo

1. Comparar el concepto con su referencia e identificar el contraste necesario en las celdas más pequeñas. Guardar la procedencia de cada fuente y exportar fondo, miniatura, superficies y símbolos por separado.
2. Revisar cada exportación sobre fondos claros y oscuros. Comprobar transparencia, recorte, pivote y escala en Unity. Mantener las cubiertas distinguibles por su patrón y coherentes en luminosidad. Capturar el tablero más denso con números, marcas y minas.
3. Usar un perfil de prueba aislado. Comprobar ambos selectores, Random, los tres presets y un Custom rectangular. Guardar una partida con marcas, salir y confirmar la descarga de la escena. Reanudar y verificar la identidad de la partida y las marcas. Completar victoria y derrota, probar Play Again y revisar las entradas de historial.
4. Inspeccionar la escena guardada y el prefab de origen del pool, y capturar la partida en vertical y horizontal. Registrar quién revisó concepto, arte e integración, junto con las correcciones, los resultados y las evidencias de cada etapa.

El [piloto Frozen](../../docs/reports/MIN-59-frozen.md) documenta esta revisión con la hoja visual, los ajustes de importación y la matriz de ejecución.
