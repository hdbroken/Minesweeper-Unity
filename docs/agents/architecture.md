# Arquitectura de Minesweeper

| Si cambia… | Empezar por… |
| --- | --- |
| Minas, proximidad, expansión de celdas vacías y marcas | [Board](../../Assets/Scripts/Core/Board.cs) y [Cell](../../Assets/Scripts/Core/Cell.cs) |
| Flujo de partida, modos de interacción, reloj y resultado | [GameController](../../Assets/Scripts/Controller/GameController.cs), [GameTimer](../../Assets/Scripts/Core/GameTimer.cs) y [TimerDriver](../../Assets/Scripts/Initialization/TimerDriver.cs) |
| Inicio y configuración de una partida | [GameInitializer](../../Assets/Scripts/Initialization/GameInitializer.cs). El menú de MainScene usa [GameManager](../../Assets/Scripts/Manager/GameManager.cs). Las escenas temáticas usan [AuthoredGameSession](../../Assets/GeneratedThemes/Runtime/AuthoredGameSession.cs). |
| Entrada de celda y actualizaciones de tablero/HUD | [CellView](../../Assets/Scripts/View/CellView.cs) recibe la interacción y [CellViewController](../../Assets/Scripts/Controller/CellViewController.cs) la delega a GameController. [BoardViewController](../../Assets/Scripts/Controller/BoardViewController.cs) expone los cambios a [BoardView](../../Assets/Scripts/View/BoardView.cs) y [HudView](../../Assets/Scripts/View/HUDView.cs). |
| Cuadrícula y reutilización de celdas | [PrefabBoardCellSource](../../Assets/Scripts/View/PrefabBoardCellSource.cs) y [CellViewPool](../../Assets/Scripts/View/CellViewPool.cs). Los tableros temáticos reutilizan la cuadrícula guardada cuando coincide con el tamaño configurado. |
| Sprites de celda, animaciones, decoración y encuadre del tema | [LayeredCellPresentation](../../Assets/GeneratedThemes/Runtime/LayeredCellPresentation.cs), [BoardDecorationSettings](../../Assets/Settings/BoardDecorationSettings.asset) y [ResponsiveGamePanel](../../Assets/GeneratedThemes/Runtime/ResponsiveGamePanel.cs). La [guía de temas](../../Assets/GeneratedThemes/README.md) ubica prefabs, atlas, materiales y herramientas de Editor. |

GameInitializer crea Board, GameTimer y GameController, conecta TimerDriver e inicializa BoardView y HudView. Al reiniciar libera la vista y las suscripciones de la partida previa. Board crea las celdas al construirse y distribuye las minas al aceptar la primera revelación. GameController decide la victoria cuando se revelan todas las celdas seguras y la derrota cuando se revela una mina.

Board cuenta las minas de cada celda segura en sus hasta ocho vecinas inmediatas, incluidas las diagonales. Al revelar una celda vacía, usa la misma vecindad para recorrer las celdas vacías conectadas y revelar las numeradas del borde sin seguir a través de ellas. La expansión respeta las minas, las banderas y las dudas.

## Generación del tablero

La versión 1 acepta una semilla explícita de 32 bits sin signo mediante el constructor de Board. El constructor sin semilla toma cuatro bytes del generador criptográfico del sistema y los interpreta en orden little-endian. Board expone la semilla elegida y la versión. Para reproducir la distribución se necesitan la versión, la semilla, las dimensiones, el número de minas y las coordenadas de la primera revelación aceptada.

Las coordenadas empiezan en cero. Los candidatos se recorren por filas ascendentes, con la columna como índice interior ascendente. Se excluyen la apertura y sus vecinas inmediatas dentro del tablero. Las marcas no intervienen en el muestreo. El máximo para cualquier apertura es columnas × filas − min(columnas, 3) × min(filas, 3).

SplitMix64 parte de la semilla extendida a 64 bits sin signo. En cada paso suma 0x9E3779B97F4A7C15 al estado módulo 2^64 y mezcla el valor con desplazamientos XOR de 30, 27 y 31 bits y multiplicadores 0xBF58476D1CE4E5B9 y 0x94D049BB133111EB, en ese orden. Se toman los 32 bits superiores del resultado. En cada paso de Fisher–Yates parcial, se multiplica ese valor por el número de candidatos restantes y se usan los 32 bits superiores del producto como desplazamiento dentro del tramo restante. Se intercambia el candidato elegido con el primero del tramo y se lo marca como mina. Esto usa exactamente un paso por mina, con una diferencia de a lo sumo un valor de entrada entre los intervalos del escalado.

Las pruebas del modelo se ejecutan en Unity Test Runner (EditMode → BoardTests) o con `unity test . --mode EditMode --filter BoardTests`.

Las referencias de cámaras, HUD y sesión se editan en escenas y prefabs. Para un cambio de apariencia, comprobar primero el prefab del tema y mantener la lógica compartida de Board y GameController.

## Recuperación del perfil invitado

[GuestSnapshotStore](../../Assets/Scripts/Core/GuestSnapshotStore.cs) valida el principal, el respaldo y el archivo pendiente con las mismas reglas. Los escritores de la aplicación mantienen un handle exclusivo sobre `guest.json.lock` durante la escritura y la recuperación. El archivo de bloqueo permanece en disco para evitar carreras al borrarlo. Antes de crear `guest.json.pending`, se compara el principal con la revisión leída por la sesión. Un escritor desactualizado recibe `WriteConflict` y deja intactos los tres archivos.

El principal válido es la fuente confirmada. El respaldo del mismo invitado puede rotar cuando sus contadores acumulados, récords y checkpoint registrado son compatibles con una versión anterior. Un respaldo incompatible, corrupto o con evidencia de divergencia bloquea la escritura. El pendiente se conserva incluso cuando su JSON es válido. `TryRecover` puede archivarlo, junto con un respaldo protegido si corresponde, con un nombre único `.preserved-<GUID>`. La recuperación nunca promueve un pendiente ni fusiona estadísticas. Un principal ausente o incompatible con un respaldo existente mantiene el perfil de respaldo en solo lectura.

[GuestProfileSession](../../Assets/Scripts/Core/GuestProfileSession.cs) expone el estado de cada archivo y el motivo del bloqueo. `TryRecover` vuelve a comprobar el disco una vez. Si hubo un conflicto y el principal cambió, la sesión adopta el principal y descarta las actualizaciones en memoria de la versión anterior. Si el principal conserva la misma revisión tras un error de E/S, la sesión puede reintentar el guardado. `TrySave` confirma por separado si publicó el snapshot. Los archivos archivados quedan disponibles para revisión manual.

## Límites de las estadísticas

La lectura y el guardado usan las mismas invariantes de contadores, rachas, récords, subtotales y tiempo activo. Las victorias y derrotas históricas conservan su atribución original cuando se desconoce la dificultad. Un checkpoint registrado solo es válido si su tiempo se puede sumar al total confirmado. Los archivos rechazados conservan su contenido para diagnóstico.

Una notificación inválida o que excede la capacidad de un contador o de `TimeSpan` se descarta con un aviso. Se conservan el último snapshot y el último checkpoint válidos. La revelación y las notificaciones de fin de partida siguen su curso. El reloj de juego ignora deltas no positivos o no finitos y se mantiene en `TimeSpan.MaxValue` si la acumulación alcanza su límite.

## Identidades de partidas resueltas

Un único checkpoint activo permite rechazar resultados de otra partida mientras hay una en curso. Cuando se resuelve y el checkpoint se limpia, ese enfoque pierde la identidad y un aviso tardío de inicio puede volver a contar la misma partida. Conservar todas las identidades evitaría esa pérdida a costa de hacer crecer el perfil sin límite.

Se conservan las últimas 128 identidades resueltas por orden de resolución, incluidos los abandonos. El resultado, la limpieza del checkpoint y la incorporación al historial se guardan en el mismo snapshot. Una escritura interrumpida conserva lo que la sesión ya sabe en memoria y la reapertura parte del principal confirmado. Si ese principal contiene un checkpoint estadístico antiguo sin tablero, el arranque aplica la regla de abandono existente y registra su identidad. Un pendiente no confirma ningún resultado.

La deduplicación persiste mientras el ID permanezca en el historial del snapshot disponible. Un respaldo anterior puede tener una ventana más antigua. Los perfiles anteriores empiezan con el historial que traigan, vacío si el campo está ausente. Los avisos de IDs ya desalojados o anteriores al historial quedan fuera de la garantía. El contrato sigue distinguiendo creación, primer inicio aceptado y resolución por `MatchId`, con la misma identidad en todo el ciclo. Una reanudación conserva esa identidad.

## Estado del perfil en Estadísticas

[ProfileStatisticsCoordinator](../../Assets/Scripts/Manager/ProfileStatisticsCoordinator.cs) toma el estado de la sesión y entrega una vista de solo lectura a la pantalla guardada en [MainScene](../../Assets/Scenes/MainScene.unity). La tabla abre con los totales actuales. Cuando hay progreso temporal y existe una versión confirmada, el botón de totales permite comparar con el último guardado o con el respaldo.

La pantalla ofrece recuperación para un pendiente o historial protegido, reintento para un error de guardado transitorio y recarga para un conflicto. Si la base sigue siendo la misma, el coordinador intenta guardar el progreso en memoria después de recuperar la escritura. Si el principal cambió, prevalece la versión confirmada y la pantalla informa cuando se descartó la rama temporal. Un respaldo recuperado y un principal ilegible se identifican como tales. La pantalla no ofrece restaurar ni reemplazar esos archivos.

## Contrato de partida pendiente (MIN-24)

El perfil invitado admite una sola partida pendiente. El estado de juego se identifica con el mismo `MatchId` desde la creación hasta el resultado. El modelo `SavedMatchState` es independiente de Unity. Su versión de esquema 1 y la versión del algoritmo de minas son límites independientes. Un lector futuro debe rechazar versiones desconocidas y limitar los datos antes de materializar sus colecciones.

El esquema contiene identidad, dificultad, tema, filas, columnas, minas, semilla, versión de generación, apertura opcional (columna y fila), listas ordenadas de índices revelados, con bandera y con duda (fila × columnas + columna), tiempo activo en ticks, modo de interacción y constancia de inicio estadístico. La apertura determina si el tablero ya se generó y si se aceptó el inicio. Sin apertura puede haber marcas, pero no revelaciones, tiempo ni inicio estadístico. El indicador estadístico lo proporciona la capa de perfil según su checkpoint activo. Puede faltar aunque el juego haya arrancado si se rechazó el inicio estadístico. Las tres listas son disjuntas y se limitan al tamaño de la configuración admitida. Con apertura, debe estar revelada su casilla y el estado debe seguir pendiente. Minas, proximidad y contadores se reconstruyen.

La captura se toma después de completar la mutación, incluida cualquier expansión, y de evaluar su resultado. El controlador ofrece una notificación por acción completada y captura el tablero resultante, con independencia de cómo se revelaron las celdas. La restauración hidrata el modelo sin clics ni eventos de casilla, inicio o resultado. Mantiene el reloj detenido y bloquea entrada hasta que la composición conecte sus vistas y estadísticas y active el controlador. Al activarse, una partida iniciada continúa desde sus ticks guardados y una partida sin apertura espera el primer revelado. El tiempo fuera de la sesión no se acumula.

## Persistencia de una partida pendiente (MIN-25)

El perfil escribe el esquema 2 y lee los esquemas 1 y 2. El campo `pendingMatch` del esquema 2 es obligatorio y admite una partida o `null`. El tablero pendiente versiona por separado su esquema y su algoritmo de generación. Se validan las dimensiones, las listas acotadas de celdas, los datos del tablero y la identidad, dificultad y tiempo exactos del checkpoint asociado. La versión 2 del checkpoint estadístico requiere su tablero. El principal confirmado sigue siendo la autoridad y un archivo de escritura pendiente nunca se promueve por sí solo.

Un checkpoint estadístico antiguo con inicio registrado conserva la regla de abandono al abrir el perfil. Se contabiliza una vez con su tiempo registrado y la revisión anterior queda como respaldo en esa operación. Un checkpoint opaco sin registro estadístico se conserva como dato histórico. Cuando se crea una partida guardable pasa a `legacyCheckpoint` y se conserva en las escrituras posteriores. Ni su estructura ni sus totales permiten reconstruir un tablero o atribuirle un abandono.

`TryCreatePendingMatch` registra el tablero antes de la primera revelación. Después de una mutación completa, `TrySavePendingMatch` guarda el tablero y el reloj y registra el inicio en la misma revisión si la captura ya señala el inicio estadístico. Al suspender, se detienen la entrada y el reloj antes de guardar. Para restaurar, se toma `PendingMatch`, se hidrata con `GameController.Restore` y se activa después de conectar la sesión. La restauración no envía un nuevo inicio y no depende de que el ID figure en el historial de 128 resoluciones.

`TryDiscardPendingMatch` y `TryResolvePendingMatch` actúan sobre la identidad pendiente y publican su eliminación junto con las estadísticas que correspondan. Un descarte anterior a la primera revelación no suma abandono. Si se gana en la primera revelación, inicio y resultado entran en la misma revisión. Los métodos `Try` devuelven `true` solo cuando se confirma la escritura. Un fallo de escritura puede dejar progreso temporal consultable en la sesión mientras el último snapshot confirmado permanece intacto.

## Checkpoints de partidas

En el flujo del menú principal, **Play** retoma la única partida pendiente del perfil. Sin partida pendiente, abre la configuración. **Jugar de nuevo** descarta la partida actual y crea otra de la misma configuración con una identidad y semilla distintas. Solo se registra abandono si la partida descartada había empezado. El menú principal y la suspensión conservan el tablero. Las escenas abiertas directamente como vistas previas en el Editor mantienen la configuración original de prueba.

El guardado se intenta al crear la partida, al completar la primera revelación aceptada, al obtener un resultado, al descartar, al suspender y al salir de la escena o aplicación. Mientras la escena está activa, se comprueba por cuadro el vencimiento del checkpoint. La captura y escritura se hacen como máximo una vez cada cinco segundos entre esos eventos y solo si cambiaron el tablero, el modo o el tiempo. La expansión completa se captura como una sola acción. El reloj se restaura detenido, omite el primer delta al montar la escena y se activa después de conectar las vistas si la partida ya había empezado.

Con almacenamiento operativo y el bucle de Unity activo, el progreso puede quedar sin confirmar durante hasta cinco segundos, más la espera hasta el siguiente cuadro y la duración de la escritura. Si el sistema termina la aplicación antes de ejecutar el guardado de suspensión o salida, se recupera el último checkpoint confirmado. En móvil, agrupar cambios reduce escrituras y evita serializar por toque. La escritura atómica sigue siendo síncrona y puede afectar el cuadro del checkpoint en almacenamiento lento. No se midió su latencia en dispositivos físicos.

Estadísticas indica si el checkpoint está confirmado o si los cambios se conservan solo en memoria. En ese estado, Play puede retomar el tablero temporal durante el proceso actual. Volver a abrir la aplicación parte del último snapshot confirmado disponible.

## Preferencias offline

[PlayerPreferences](../../Assets/Scripts/Core/PlayerPreferences.cs) valida un valor inmutable. Los valores iniciales son música y efectos habilitados, con volumen independiente de 1, vibración habilitada, tema Beach, dificultad Easy y Custom de 9 × 9 con 10 minas. El volumen se guarda aunque se silencie el canal. Custom usa las mismas reglas que una partida nueva.

El coordinador de Ajustes debe abrir una instancia de [PlayerPreferencesSession](../../Assets/Scripts/Core/PlayerPreferencesSession.cs) con `OpenLocal()` al iniciar y compartirla con los consumidores de esa escena. Al abrir el panel, lee `Current`. Durante un ajuste, `Apply` publica el valor inmediatamente mediante `Changed`. Debe llamar a `TryCommit` al confirmar el cambio o al cerrar la edición y tratar un resultado falso como cambios disponibles solo en memoria. `TryReset` aplica y guarda los valores iniciales. Esta entrega cubre el contrato y su persistencia. Los controles del panel y los consumidores de audio se integran por separado.

`preferences.json` usa un esquema explícito y vive junto al perfil en la ruta local de Unity. Un archivo separado permite inspeccionar, copiar, validar y restablecer los ajustes de forma independiente. PlayerPrefs simplificaría las escrituras de valores sueltos, pero usa almacenamiento específico de plataforma y no publica el conjunto validado como una unidad. Incluir estos datos en `guest.json` acoplaría cambios frecuentes, recuperación y reset al progreso del jugador. Una base de datos introduciría complejidad de esquema, dependencias y recuperación para un documento pequeño.

La sesión guarda solo al confirmar y evita reescribir el mismo contenido confirmado. Escribe y vacía un temporal en el mismo directorio antes de publicar el archivo. Si la lectura falla o los datos son inválidos, usa los valores iniciales en memoria. Una versión incompatible se conserva hasta un reset explícito. Si falla la escritura, el último archivo publicado queda disponible y la sesión retiene los valores en memoria. Los tests usan directorios independientes para perfil y preferencias. Para pruebas que entren en Play Mode, asignar `PlayerPreferencesSession.TestRootSessionKey` antes de cargar la escena, además de la ruta de prueba del perfil.

## Audio y vibración

Cada escena del build tiene un objeto `Scene Feedback` guardado con dos AudioSource 2D. El primero reproduce música en bucle y el segundo usa PlayOneShot para efectos. Dos canales independientes permiten cambiar volumen y silencio al instante con la sesión de preferencias de esa escena. Un AudioMixer sería apropiado para buses, procesamiento o transiciones más complejas. Este alcance requiere dos controles y admite fuentes directas.

Solo el dueño de la escena activa puede reproducir. La música se pausa al suspender la aplicación o perder la escena activa, y continúa en la misma posición al volver. Al descargar la escena se detienen ambas fuentes. La siguiente escena abre sus preferencias persistidas y comienza su pista desde el inicio. Reiniciar una partida conserva el dueño de audio de la escena. Para asignar una pista temática, editar el clip del AudioSource de música de Beach, Forest o Space. Los efectos se asignan en los campos de Scene Feedback. Un clip sin asignar se omite.

GameInitializer conecta y desconecta la sesión de partida. La señal de acción aceptada sale después de procesar toda la mutación, por lo que se reproduce un único efecto base por revelado o marca y, cuando corresponde, el resultado. Los botones de navegación tienen un listener guardado en la escena. La vibración se dispara una vez por acción de celda, incluso una derrota, y respeta la preferencia y la capacidad anunciada por Android o iOS. Restaurar una partida no emite esta señal. Se requiere un dispositivo físico para comprobar la respuesta del motor.

Los WAV de `Assets/Settings/FeedbackAudio` son recursos provisionales propios generados para el proyecto mediante síntesis de ondas sinusoidales con envolvente de entrada y salida. Son mono PCM de 16 bits a 22.050 Hz y se pueden sustituir desde el Inspector. Su síntesis no utiliza muestras, grabaciones, melodías ni licencias de terceros.

## Pantalla de ajustes del menú

MainScene conserva su página Settings y su navegación. Los controles muestran la sesión del dueño de audio, con vista previa inmediata para los dos canales y confirmación de persistencia al pulsar Back. El volumen sigue visible mientras el canal está silenciado. Los botones de tema y dificultad recorren los valores disponibles. Reset Settings solicita confirmación y actualiza solo las preferencias. Si falla la escritura, el aviso queda en el panel. Un segundo Back permite seguir jugando con los valores en memoria.

## Valores iniciales para una partida nueva

Play abre la configuración con el tema, la dificultad y las dimensiones Custom de la sesión de preferencias del menú. Cambiar una selección en esta pantalla no cambia las opciones predeterminadas de Ajustes. La última configuración Custom se guarda cuando se acepta la navegación a la partida nueva. Un error al guardar las dimensiones se registra y permite jugar. Continue usa la configuración de la partida pendiente y Play Again vuelve a usar la solicitud ya activa del tema.
