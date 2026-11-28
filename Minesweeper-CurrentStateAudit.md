# Auditoría del estado actual de Minesweeper

## 1. Resumen ejecutivo

La rama `main` contiene las reglas centrales de Buscaminas, un menú de arranque y un HUD básico. Es la única ruta incluida en el build. Beach, Forest y Space reutilizan las reglas del juego, tienen tableros y HUD propios y se abren como escenas independientes. El menú publicado no ofrece seleccionarlas.

El mayor problema del flujo principal es el cierre de partida. El controlador emite victoria o derrota, pero `GameManager` vuelve al menú sin mostrar el resultado ni cerrar la sesión desde un punto común. Las celdas se alojan en un objeto raíz independiente del panel que se oculta. El recorrido de vuelta y arranque repetido deja suscripciones al HUD que se acumulan. Las tres escenas temáticas tienen una sesión con limpieza propia, un mensaje de fin y reinicio.

Todos los perfiles examinados usan radio 1, equivalente a las ocho posiciones adyacentes acotadas por los bordes. El código y el Inspector todavía permiten cambiar N y la expansión usa el mismo radio. La decisión de producto es conservar exclusivamente el comportamiento clásico en el alcance futuro. La auditoría preserva la implementación actual. La compilación de Unity y las pruebas dirigidas de las cuatro escenas pasaron. Las pruebas de MainScene reprodujeron los fallos de cierre y retorno.

## 2. Identificación y alcance de la auditoría

| Dato | Resultado |
| --- | --- |
| Fecha y checkout | 28/11/2026, `C:/Users/Martin/Programacion/Minesweeper` |
| Rama y commit | `main`, `c0537a679127a21ff921ee3d90756a5c91f7ef00` |
| Working tree inicial | Limpio, incluidos archivos no rastreados visibles para Git |
| Comparación local | `main`, `origin/main` local y `main` de GitHub coinciden. Git local devolvió 0/0 y la comparación mediante el conector de GitHub devolvió `identical`, 0 commits por delante, 0 por detrás y 0 archivos diferentes. La consulta directa `git ls-remote` falló por conectividad y se resolvió con el conector. |
| Unity | `6000.3.5f2`, revisión `3fa8bc678cb0` en [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt#L1). El binario instalado coincide. |
| Reglas y estilo | `AGENTS.md` y las instrucciones suministradas para este checkout. Se aplicó el análisis Unity en línea, el criterio de estilo C# y Codebase Memory. Hay una plantilla `templates/unity-csharp.editorconfig` y no se encontró un `.editorconfig` activo. Las reglas particulares de arte e identidad de Mandala no describen este juego. |
| Inspección | 25 C# en `Assets/Scripts`, 7 runtime y 2 Editor de temas, `Assets/NOSUBIR/TestBoard.cs`, dos shaders propios, escenas/prefabs, referencias serializadas, settings y comparación Git. Los paquetes y DOTween se revisaron en sus puntos de integración. |
| Cobertura del grafo | Se comprobó la generación actual y 37 rutas de código/shader. Las 35 C# coincidieron con metadatos sin alertas registradas. Los dos shaders carecían de metadatos de frescura en el índice y se leyeron directamente. Los eventos y enlaces Unity se contrastaron por código y YAML. El archivo de instrucciones de la skill Codebase Memory no fue legible desde el sandbox. |

**Fuentes.** El código y los assets del checkout son la referencia del estado actual. Se leyó el PDF de tres páginas `Buscaminas Arquitectonico.pdf` de `C:/Users/Martin/Downloads/Buscaminas` y el archivo `12-MinesweeperContrast.md` de `C:/Users/Martin/Downloads/Pack Attack/Pack-Attack ChatGPT/output/PackAttack-Documentacion-Corregida`. La comparación histórica usa el SHA que identifica el Markdown y la diferencia Git local entre ese SHA y HEAD. [PDF histórico](<C:/Users/Martin/Downloads/Buscaminas/Buscaminas Arquitectonico.pdf>) · [Análisis histórico](<C:/Users/Martin/Downloads/Pack Attack/Pack-Attack ChatGPT/output/PackAttack-Documentacion-Corregida/12-MinesweeperContrast.md>) · [Repositorio público](https://github.com/hdbroken/Minesweeper-Unity) · [Comparación de HEAD con main](https://github.com/hdbroken/Minesweeper-Unity/compare/c0537a679127a21ff921ee3d90756a5c91f7ef00...main)

**Estructura.** `Assets/Scripts` aloja reglas, coordinación, composición, vistas y contratos. `Assets/Scenes` y `Assets/Prefabs` contienen la ruta principal. `Assets/GeneratedThemes` agrupa composición, art, prefabs, materiales, shaders y autoría para los tres temas. `Assets/Settings`, `ProjectSettings` y `Packages` definen configuración y dependencias. `docs/agents` describe recorridos técnicos. `ArtReview` conserva propuestas y `Assets/NOSUBIR` contiene pruebas exploratorias versionadas.

## 3. Arquitectura actual

```mermaid
flowchart TD
  Start[MainMenuView] --> Manager[GameManager]
  Manager --> Init[GameInitializer]
  Theme[AuthoredGameSession] --> Init
  Init --> GC[GameController]
  Init --> BVC[BoardViewController]
  Init --> Driver[TimerDriver]
  Init --> BV[BoardView y HudView]
  Driver --> Timer[GameTimer]
  GC --> Timer
  Click[CellView] --> CVC[CellViewController]
  CVC --> GC
  GC --> Board[Board y Cell]
  Board -->|eventos reenviados por GameController| BVC
  BVC -->|cambio de celda y contador| BV
  BVC -->|modo y consulta de tiempo| BV
  GC -->|resultado| Manager
  GC -->|resultado| Theme
  BV --> Source[IBoardCellSource]
  Source --> Pool[Cuadrícula guardada o CellViewPool]
  Click --> Presentation[CellPresentation temática o render básico]
```

**Composición y ciclo de vida.** `MainMenuView.OnEnable/OnDisable` conecta y quita el listener de Inicio. `GameManager.StartGame` inicializa la sesión, conecta los eventos de resultado y HUD y alterna la visibilidad. En los temas, `AuthoredGameSession.Start` invoca `RestartGame`, desconecta la sesión anterior, reinicializa, conecta y limpia el texto de estado. `GameInitializer.InitializeGame` crea las dependencias por partida, entrega el reloj al driver, prepara cámara, tablero y HUD. `Shutdown` libera la vista, desconecta el adaptador y ejecuta `Dispose` del controlador. Las vistas también liberan listeners y corutinas al deshabilitarse y los temas cancelan animaciones al desactivarse. La ruta principal aplica una limpieza incompleta al terminar o regresar por el menú. [MainMenuView.cs](Assets/Scripts/View/MainMenuView.cs#L19) · [GameManager.cs](Assets/Scripts/Manager/GameManager.cs#L20) · [AuthoredGameSession.cs](Assets/GeneratedThemes/Runtime/AuthoredGameSession.cs#L14) · [GameInitializer.cs](Assets/Scripts/Initialization/GameInitializer.cs#L28) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L84)

**Reglas y eventos.** `GameState` enumera `Playing`, `Won` y `Lost`. `CellInteractionMode` distingue `Reveal`, `Flag` y `Question`, y `CellMarkState` distingue marcas de la celda. El flujo es síncrono. El clic llega al controlador desde el callback de la celda. `Board` emite coordenadas, `GameController` reexpone los eventos con `add/remove` delegados, y `BoardViewController` actualiza la celda o el contador. `HudView` escucha el modo y consulta el reloj en una corutina. Al terminar, `FinishGame` revela todo, detiene el reloj, escribe a consola y publica el resultado. El método suscrito `HandleCellRevealed` está vacío en la práctica. [Board.cs](Assets/Scripts/Core/Board.cs#L33) · [GameController.cs](Assets/Scripts/Controller/GameController.cs#L54) · [GameController.cs](Assets/Scripts/Controller/GameController.cs#L165) · [BoardViewController.cs](Assets/Scripts/Controller/BoardViewController.cs#L48) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L157)

```mermaid
flowchart TD
  A[Inicio en MainScene o Start del tema] --> P[Playing y reloj en marcha]
  P --> C{Acción en una celda}
  C -->|Marcar| M[Alternar o reemplazar la marca]
  M --> P
  C -->|Revelar sin marca| R{¿Es mina?}
  R -->|Sí| L[Lost]
  R -->|No| E[Expandir si el valor es cero]
  E --> Q{¿Todas las seguras reveladas?}
  Q -->|Sí| W[Won]
  Q -->|No| P
  L --> F[Revelar tablero y detener reloj]
  W --> F
  F --> G[MainScene muestra el menú]
  F --> T[Tema conserva tablero y muestra texto]
```

**Patrones aplicados.** Separación modelo, coordinación y vista con composición manual de dependencias. Observador mediante eventos C# en vez de un servicio de mensajería. Estrategia de presentación mediante `CellPresentation` y `LayeredCellPresentation`. Adaptación de eventos del tablero a la UI en `BoardViewController`. Pool de instancias de prefab en `CellViewPool`. Los estados se controlan con enums y condiciones, sin clases del patrón State. Las escenas se componen mediante prefabs y referencias de Inspector. `GameManager` es un componente de escena, sin evidencia de Singleton ni navegación global.

**SOLID y dependencia del motor.**

| Principio | Evidencia e impacto |
| --- | --- |
| SRP | `Board`, `Cell` y `GameTimer` separan sus tareas. `GameManager` mezcla transición, conexión y limpieza de una forma que permite pérdidas de simetría. `HudView` mantiene dos esquemas de controles. |
| OCP | Se incorporaron temas reutilizando las reglas y extendiendo el contrato de presentación. Agregar modos sigue requiriendo tocar el flujo central y el HUD. |
| LSP | Los temas materializan los contratos de presentación y superficie. Los puntos de extensión se identifican por lectura. No hay una suite de contratos que asegure sustituciones. |
| ISP | `IBoardCellSource` ofrece una sola operación. `IBoardView` declara cuatro, pero la composición recibe `BoardView` concreto y carece de un consumidor de esa interfaz. |
| DIP | `BoardView` usa `IBoardCellSource` y crea `PrefabBoardCellSource` internamente. `CellView` delega a `CellPresentation`. La inyección por constructor de objetos concretos facilita aislar partes sin implicar inversión general de dependencias. |

`Board`, `Cell`, `GameTimer` y `DecorationDistribution` se compilaron y ejecutaron fuera del motor. `GameController` encapsula reglas de partida y depende de Unity por `Debug.Log`. `CameraController` depende de `Camera`, `Screen` y `Mathf`. El runtime de presentación utiliza MonoBehaviour, renderizadores, uGUI/TMP y DOTween. [IBoardView.cs](Assets/Scripts/Interface/IBoardView.cs#L1) · [BoardView.cs](Assets/Scripts/View/BoardView.cs#L41) · [CellPresentation.cs](Assets/Scripts/View/CellPresentation.cs#L4) · [CameraController.cs](Assets/Scripts/Controller/CameraController.cs#L32)

**Datos y recursos.** La cuadrícula y el estado viven en memoria y se reconstruyen en cada partida. `GameInitializer` serializa la configuración de partida. `BoardDecorationSettings` es un ScriptableObject de presentación con 30 %, tamaño 0,6 y semilla 37. El reparto de decoración es estable por semilla y se separa del azar de minas. `PrefabBoardCellSource` usa las 72 celdas guardadas si coincide el tamaño. En los demás casos conserva un pool hasta el máximo usado en esa vista y vuelve a vincular modelos al reiniciar. Los assets artísticos se referencian por prefab/material. No se encontró guardado de partida o récord, catálogo de cargas ni cambio de escena en el código del juego. [GameInitializer.cs](Assets/Scripts/Initialization/GameInitializer.cs#L11) · [BoardDecorationSettings.asset](Assets/Settings/BoardDecorationSettings.asset#L16) · [DecorationDistribution.cs](Assets/Scripts/View/DecorationDistribution.cs#L6) · [PrefabBoardCellSource.cs](Assets/Scripts/View/PrefabBoardCellSource.cs#L27) · [CellViewPool.cs](Assets/Scripts/View/CellViewPool.cs#L23)

## 4. Inventario de sistemas y responsabilidades

| Sistema | Tipos y responsabilidad |
| --- | --- |
| Dominio | `Board` usa `Cell[,]`, contadores, azar y expansión con `Queue<(Cell,int,int)>` y `HashSet<(int,int)>`. `Cell` conserva mina, revelado, marca, proximidad e indicador de interacción. `GameTimer` acumula `TimeSpan`. `CellMarkState` y `CellInteractionMode` tipan marcas y herramientas. |
| Sesión | `GameController` arbitra resultado y entrada. `GameState` define el ciclo. `GameInitializer` compone, `TimerDriver` envía `Time.deltaTime`, `GameManager` controla el recorrido principal y `AuthoredGameSession` el temático. |
| Adaptadores | `CellViewController` delega coordenadas. `BoardViewController` adapta eventos, dimensiones, modos y tiempo. `CameraController` centra y calcula tamaño ortográfico de la escena principal. |
| Tablero y entrada | `BoardView` vincula vistas y modelos, distribuye decoración y actualiza profundidad vecina. `CellView` procesa clic y dibuja o delega. `IBoardView` declara el contrato de tablero. `IBoardCellSource`, `PrefabBoardCellSource` y `CellViewPool` cubren obtención, centrado y reutilización. |
| UI | `MainMenuView` atiende Inicio. `HudView` muestra tiempo, contador y modo, y reexpone acciones del `HamburgerMenuView`. `ModeButtonState` refleja la herramienta seleccionada. |
| Presentación | `CellPresentation` y `BoardSurface` son contratos extensibles. `LayeredCellPresentation` dibuja por capas. `RevealedCellDepth` y `GroundBoardSurface` controlan parámetros de shader mediante `MaterialPropertyBlock`. `BoardDecorationSettings` y `DecorationDistribution` controlan la decoración. |
| Encuadre y animación | `ResponsiveGamePanel` sincroniza safe area, composición y cámara. `TweenButtonFeedback`, `TweenPanelEntrance` y `LayeredCellPresentation` aplican tweens. `BoardGround.shader` dibuja juntas y relieve. `RevealedDepth.shader` sombrea bordes expuestos. |
| Autoría y prueba exploratoria | `BoardPrefabAuthoring` hornea celdas y refresca decoración por menú de Editor. `ThemeAtlasSlicer` extrae regiones alfa, escribe PNG y manifiesto y respeta descartes de bosque. `SplitAtlases.ps1` lo invoca desde la CLI y `SplitV2Assets.ps1` conserva un punto de entrada compatible. `TestBoard` crea un modelo en `Start` dentro del área exploratoria `Assets/NOSUBIR`. |


## 5. Estado funcional del juego

Cada fila usa una clasificación para el alcance que se indica. Las comprobaciones del modelo se ejecutaron por separado. Las pruebas de Unity cubren bindings y recorrido por callbacks. Las pruebas de puntero y render reales siguen pendientes.

| Funcionalidad | Clasificación | Estado y evidencia |
| --- | --- | --- |
| Dimensiones y cantidad de minas en Inspector | Implementada y verificada | El constructor admite dimensiones positivas, producto hasta `int.MaxValue` y minas entre 0 y total menos una. Se comprobaron perfiles válidos e inválidos en el modelo. Los tamaños extremos siguen limitados por recursos. [Board.cs](Assets/Scripts/Core/Board.cs#L41) |
| Configuración por jugador, niveles y progresión | No implementada | `ConfigureBoard` y los campos serializados permiten autoría o llamadas desde código. Inicio abre el perfil fijo de la escena, sin selector, progresión ni Wave. [GameInitializer.cs](Assets/Scripts/Initialization/GameInitializer.cs#L54) · [MainMenuView.cs](Assets/Scripts/View/MainMenuView.cs#L19) |
| Distribución de minas y números clásicos | Implementada y verificada | `System.Random` y rechazo de posiciones repetidas. Se verificaron 10 minas únicas y todos los conteos de casillas seguras de un tablero 8×9. El modelo genera antes del primer clic y puede perderse de inmediato. [Board.cs](Assets/Scripts/Core/Board.cs#L62) |
| Proximidad configurable N | Descartada por decisión de producto | Todavía existe en `_proximityRange`, `CalculateProximity` y `AutoRevealCells`. Los perfiles vigentes heredan 1. El futuro contrato limita la vecindad a ocho posiciones. [GameInitializer.cs](Assets/Scripts/Initialization/GameInitializer.cs#L15) · [Board.cs](Assets/Scripts/Core/Board.cs#L93) |
| Revelado y expansión de vacíos en el modelo | Implementada y verificada | El descubrimiento bloquea bandera y duda. La expansión visita vacíos con cola, abre el borde numerado y respeta marcas. Se ejecutaron casos 3×3 sin minas y 1×3. El camino desde el callback de celda también se ejercitó en Unity. [Board.cs](Assets/Scripts/Core/Board.cs#L132) · [CellView.cs](Assets/Scripts/View/CellView.cs#L77) |
| Bandera y signo de pregunta en el modelo | Implementada y verificada | Cada herramienta alterna su marca con vacío o reemplaza la otra. Se verificó que Question reemplaza Flag, disminuye el contador y se puede retirar. El contador representa minas menos banderas. [Cell.cs](Assets/Scripts/Core/Cell.cs#L34) · [Board.cs](Assets/Scripts/Core/Board.cs#L195) |
| Controles de modo en MainScene | Parcialmente implementada | Botón combinado Reveal/Flag. Falta acceso a Question en esta ruta aunque exista en el modelo. [MainScene.unity](Assets/Scenes/MainScene.unity#L2132) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L131) |
| Controles de modo en los temas | Implementada y verificada | Se ejecutaron Pala, Bandera y Duda en Play Mode. La representación de la selección se conecta por separado. La interacción no impone un ciclo de marcas. [HUD.prefab de Forest](Assets/GeneratedThemes/Prefabs/Forest/HUD.prefab#L1899) · [ModeButtonState.cs](Assets/Scripts/View/ModeButtonState.cs#L16) |
| Victoria y derrota en reglas | Implementada y verificada | Mina implica derrota. Todas las seguras abiertas implican victoria. Ambos finales bloquean las acciones de celda, revelan todo y detienen el reloj. [GameController.cs](Assets/Scripts/Controller/GameController.cs#L114) |
| Presentación de fin en MainScene | Implementada con problemas detectados | Play Mode confirmó la vuelta inmediata al menú sin mensaje ni pantalla de resultado y nueve celdas activas después de perder. `BoardView` y el padre físico de las celdas son objetos distintos. Véase §11. [GameManager.cs](Assets/Scripts/Manager/GameManager.cs#L33) |
| Presentación de fin en escenas temáticas | Parcialmente implementada | Board revelado y texto de victoria o fin de partida. Reinicio desde el panel de opciones. Falta una pantalla de fin equivalente a la especificación histórica. [AuthoredGameSession.cs](Assets/GeneratedThemes/Runtime/AuthoredGameSession.cs#L15) |
| Temporizador | Implementada con problemas detectados | El modelo pasó arranque, avance y detención. Comienza al crear la sesión y el HUD refresca cada 0,1 s. MainScene usa milisegundos por defecto y reinicia el componente de minutos al superar 59. Los temas usan minutos totales. El menú de opciones no pausa el reloj. [TimerDriver.cs](Assets/Scripts/Initialization/TimerDriver.cs#L12) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L157) |
| Reinicio principal y retorno voluntario | Implementada con problemas detectados | Restart invoca una nueva sesión, pero el menú puede permanecer abierto. Volver al menú solo llama a limpieza de listeners y no alterna vistas ni detiene la partida. [GameManager.cs](Assets/Scripts/Manager/GameManager.cs#L43) |
| Reinicio temático y cierre de panel | Implementada y verificada | Recompone la sesión, reinicia el reloj, resetea texto y cierra opciones. Los callbacks de retorno y ajustes se resuelven como cierre. [AuthoredGameSession.cs](Assets/GeneratedThemes/Runtime/AuthoredGameSession.cs#L15) |
| Menú principal | Parcialmente implementada | Inicio se comprobó en la escena publicada. Opciones y créditos están serializados y carecen de comportamiento conectado. Existe un objeto de salida inactivo. [MainMenuView.cs](Assets/Scripts/View/MainMenuView.cs#L6) · [MainScene.unity](Assets/Scenes/MainScene.unity#L167) |
| HUD Canvas y contador | Implementada y verificada | Se comprobó binding del Canvas y actualización de contador y reloj en los recorridos dirigidos. Se pueden colocar más banderas que minas y obtener un contador negativo. La aceptación de ese comportamiento es una decisión de UX. [BoardViewController.cs](Assets/Scripts/Controller/BoardViewController.cs#L88) |
| Cámara y ajuste de tablero | Parcialmente implementada | MainScene ajusta la cámara al inicializar la partida. Los temas usan límites del tablero, layout de proporción fija y safe area reactiva. Falta verificar interacción real, orientación y recortes. [CameraController.cs](Assets/Scripts/Controller/CameraController.cs#L32) · [ResponsiveGamePanel.cs](Assets/GeneratedThemes/Runtime/ResponsiveGamePanel.cs#L18) |
| Ratón y entrada de escritorio | Implementada según análisis estático, sin verificación funcional | `OnMouseDown` con Collider2D y protección contra UI. No se encontró control de celda por teclado ni atajo de clic secundario. [CellView.cs](Assets/Scripts/View/CellView.cs#L77) · [Cell.prefab](Assets/Prefabs/Cell.prefab#L330) |
| Touch y rendimiento móvil | No verificable con los recursos disponibles | `Input.GetTouch(0)` complementa el filtro de UI. La acción de celda sigue entrando por `OnMouseDown`. Hay módulo Android instalado y arte responsivo temático. No se ejecutó un player móvil. [CellView.cs](Assets/Scripts/View/CellView.cs#L92) |
| Persistencia de progreso, récord y preferencias | No implementada | Estado en memoria, sin lectura/escritura persistente ni presentación de Wave Máximo. [GameInitializer.cs](Assets/Scripts/Initialization/GameInitializer.cs#L33) · [MainMenuView.cs](Assets/Scripts/View/MainMenuView.cs#L19) |
| Audio, SFX y música | No implementada | Hay infraestructura de audio de Unity y módulo DOTween de audio. No se encontraron clips, mixer ni fuente/reproducción conectada a los recorridos del juego. [AudioManager.asset](ProjectSettings/AudioManager.asset) |
| VFX de eventos | Parcialmente implementada | Revelado y marcas tienen animación temática, receso y cambios visuales. No se encontraron VFX específicos de explosión, victoria o expansión masiva como evento propio. [LayeredCellPresentation.cs](Assets/GeneratedThemes/Runtime/LayeredCellPresentation.cs#L125) |
| Game Feel temático | Implementada según análisis estático, sin verificación funcional | Escala, transición de color, aparición del panel, relieve, iconografía y variación de superficies. `MainScene` usa el render básico. [TweenButtonFeedback.cs](Assets/GeneratedThemes/Runtime/TweenButtonFeedback.cs#L12) · [TweenPanelEntrance.cs](Assets/GeneratedThemes/Runtime/TweenPanelEntrance.cs#L12) |
| Beach, Forest y Space | Implementada y verificada | Las tres escenas se abrieron y ejecutaron con tablero, HUD y sesión. El acabado visual requiere una prueba gráfica. Forest tiene tierra continua y familia especial en última fila. [Guía de temas](Assets/GeneratedThemes/README.md) |
| Selección de tema desde el flujo publicado | No implementada | El menú no enlaza los temas y la lista global del build solo habilita MainScene. [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset#L7) |
| Build y preparación de publicación | Parcialmente implementada | Escena de arranque y valores básicos de Player definidos. Identidad predeterminada, sin build verificado, firma ni plataforma final acreditados. [ProjectSettings.asset](ProjectSettings/ProjectSettings.asset#L15) |

## 6. Estado de escenas, prefabs y configuraciones

**Ruta incluida en el build.** `MainScene` arranca con `MainMenuPanel` y `HUDPanel` activos y `BoardPanel` inactivo por override. Las cuatro instancias directas son `GameTimerDriver`, `GameManager`, `GameInitializer` y `BoardPanel`. El manager recibe menú, initializer, tablero y HUD por overrides, y el initializer recibe el driver. El perfil efectivo es 3×3 con una mina, distinto del default 10×10/5 del prefab. El Canvas está en Screen Space - Camera con referencia 390×844, escalado Match Width Or Height y GraphicRaycaster. La cámara ortográfica y la luz 2D están guardadas. Las celdas se instancian desde `Assets/Prefabs/Cell.prefab` con SpriteRenderer, TMP de mundo y BoxCollider2D bajo el objeto raíz `Board`. El override `_boardView` del initializer es un remanente del esquema serializado anterior. [MainScene.unity](Assets/Scenes/MainScene.unity#L3662) · [MainScene.unity](Assets/Scenes/MainScene.unity#L3735) · [MainScene.unity](Assets/Scenes/MainScene.unity#L3769) · [MainScene.unity](Assets/Scenes/MainScene.unity#L2685) · [BoardPanel.prefab](Assets/Prefabs/BoardPanel.prefab#L147)

**Temas.** Las tres escenas instancian `PortraitCamera` y `EventSystem` compartidos más `HUD`, `Environment`, `Board` y `GameSession` de su tema. Sus overrides enlazan cámara, fondo, HUD, tablero, menú y resultado donde corresponden. Los slots externos nulos de `GameSession.prefab` se completan en cada escena y deben asignarse al reutilizar el prefab. Cada tablero tiene 72 instancias guardadas de la variante temática del prefab común y límites 8,07×9,08. El perfil efectivo es 8×9 y 10 minas, con N=1 heredado. Se usa Canvas con cámara, referencia 512×1024 y modo Expand. La composición `DesignPanel` se ajusta a la safe area, y las capas de entorno mantienen relaciones con la cámara. [Beach.unity](Assets/GeneratedThemes/Scenes/Beach.unity) · [Forest.unity](Assets/GeneratedThemes/Scenes/Forest.unity#L716) · [Space.unity](Assets/GeneratedThemes/Scenes/Space.unity) · [GameSession.prefab de Forest](Assets/GeneratedThemes/Prefabs/Forest/GameSession.prefab#L107) · [Board.prefab de Forest](Assets/GeneratedThemes/Prefabs/Forest/Board.prefab#L52) · [HUD.prefab de Forest](Assets/GeneratedThemes/Prefabs/Forest/HUD.prefab#L1864)

**Integridad serializada.** Se inspeccionaron cuatro escenas de juego y 23 prefabs de sus directorios de producción. La comprobación por metadatos resolvió todos los GUID externos no reservados hallados en esos YAML, incluidos scripts de uGUI, TMP y URP, y el material `Sprite-Lit-Default` del prefab base. No se encontraron punteros `m_Script` nulos ni GUID duplicados en `Assets`. MainScene conserva el identificador `Assembly-CSharp::HUDView`, aunque el GUID apunta a `HUDView.cs` y la clase actual es `HudView`. Los temas usan `::HudView`. Unity resolvió `HudView` con `MonoScript.GetClass()` y cargó el componente en las cuatro escenas sin scripts faltantes. Se conserva como diferencia de serialización. [MainScene.unity](Assets/Scenes/MainScene.unity#L2132) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L15) · [HUD.prefab de Forest](Assets/GeneratedThemes/Prefabs/Forest/HUD.prefab#L1899)

**Entrada, render y build.** El motor usa entrada clásica (`activeInputHandler: 0`) y `StandaloneInputModule` en ambas rutas. Existe un asset `InputSystem_Actions.inputactions` referenciado por configuración del Editor, pero las acciones de tablero siguen la entrada clásica. URP 17.3.0, uGUI 2.0.0, Test Framework 1.6.0 y Pipeline 0.9.1-exp.1 están declarados. `QualitySettings` asigna `UniversalRP` por nivel de calidad y `GraphicsSettings` deja la referencia global vacía. Los temas añaden DOTween 1.3.045 en `Assets/Plugins`. MainScene es la única escena de build global. Android e iOS tienen campos de Player básicos y el Editor instalado tiene módulos Android y Windows. [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset#L7) · [ProjectSettings.asset](ProjectSettings/ProjectSettings.asset#L793) · [EventSystem.prefab](Assets/GeneratedThemes/Prefabs/Shared/EventSystem.prefab) · [manifest.json](Packages/manifest.json) · [QualitySettings.asset](ProjectSettings/QualitySettings.asset#L50)

**Material disponible fuera del flujo.** `Assets/Prefabs/Board.prefab` con GridLayoutGroup es una variante no instanciada por las cuatro escenas. La plantilla URP2D, los recursos exploratorios de `Assets/NOSUBIR` y el material de revisión fuera de `Assets` no forman parte del recorrido. Los atlas fuente, PNG de preview y manifiestos tienen uso de autoría o referencia. Su presencia no implica que el player cargue sus texturas. Los prefabs temáticos apuntan a materiales y sprites cortados mediante referencias serializadas. [Board.prefab](Assets/Prefabs/Board.prefab#L45) · [TestBoard.cs](Assets/NOSUBIR/TestBoard.cs) · [ThemeAtlasSlicer.cs](Assets/GeneratedThemes/Editor/ThemeAtlasSlicer.cs#L22)


## 7. Compilación y pruebas realizadas

| Verificación | Resultado y evidencia |
| --- | --- |
| Compilación de Unity 6000.3.5f2 | **Correcta.** La primera ejecución bajo sandbox quedó detenida en conexión al servicio de licencias y se cerró ese proceso. En el entorno anfitrión se recompilaron `Assembly-CSharp-firstpass`, `Assembly-CSharp` y `Assembly-CSharp-Editor`, con posprocesado y refresco de assets. Bee informó éxito y el Editor salió con código 0. No aparecieron errores ni advertencias CS en ese log. Hubo avisos de validación del cliente de licencia, token de actualización no disponible y cancelación Curl al cerrar. La licencia existente permitió terminar. [Log de compilación](Logs/MinesweeperAudit-CompileHost.log#L498) |
| Compilación complementaria | Roslyn del Editor, con respuestas de Bee y salida temporal separada, devolvió código 0 para los tres ensamblados. Esta comprobación cubrió C# fuera del Editor. |
| Unity Test Runner | `test list --mode all` devolvió 0 pruebas. La búsqueda de código y ensamblados del proyecto coincidió. No había suite EditMode o PlayMode registrada que ejecutar. `TestBoard` es un MonoBehaviour exploratorio. [Resultado de descubrimiento](Logs/MinesweeperAudit-Tests.json) |
| Pruebas aisladas del modelo | Diez comprobaciones con PowerShell `Add-Type` sobre código de producción. Pasaron conteos de vecindad en 8×9/10, protección Flag, reemplazo por Question y contador, expansión que excluye marcas, retirada de duda, expansión de columna única, rechazo de dimensiones/minas/N inválidos, avance y parada del reloj, reinicio del reloj y cuota determinista de 22 decoraciones para 72 celdas al 30 %. |
| Escenas en Edit Mode | Unity abrió MainScene, Beach, Forest y Space y encontró 0 scripts faltantes en sus jerarquías. `MonoScript.GetClass()` devolvió `HudView` y se encontraron HUD, BoardView y Canvas con cámara en las cuatro. El inspector serializado contó 0 celdas guardadas en la principal y 72 por tema. [Resultado de inspección](Logs/MinesweeperAudit-Inspect.json) |
| MainScene en Play Mode | Inicio habilitó 9 celdas, se comprobó avance del reloj, bandera y contador, reinicio con reutilización, derrota, victoria y parada del reloj. Reiniciar dejó el panel de opciones abierto. Tras perder se vieron en jerarquía el menú activo, BoardPanel inactivo y 9 celdas activas. Al iniciar de nuevo hubo 2 suscripciones a `OnRestartRequested`. Main Menu del HUD no mostró el menú y dejó reloj y panel activos. [Resultado de MainScene](Logs/MinesweeperAudit-Play-MainScene.json) |
| Beach, Forest y Space en Play Mode | Las tres iniciaron con 72 celdas y reloj en marcha. Pasaron bandera y contador, reemplazo por Duda, retiro de marca, revelado al ganar, derrota y parada de reloj, textos `¡Victoria!` y `Fin de partida`, cierre de opciones y reinicio con mismas instancias. Cambiar a 10×12/20 en memoria mostró 120 celdas, el retorno a 8×9 restauró las 72 guardadas y volver a la variante reutilizó el pool. [Beach](Logs/MinesweeperAudit-Play-Beach.json) · [Forest](Logs/MinesweeperAudit-Play-Forest.json) · [Space](Logs/MinesweeperAudit-Play-Space.json) |

La prueba dirigida usó el Pipeline del proyecto, botones mediante `onClick.Invoke` y las celdas mediante su callback real `OnMouseDown`. Se eligió una mina y las seguras a partir del modelo ya generado para reproducir ambos resultados sin depender del azar. Se cambió el tamaño solo en memoria durante Play. La primera ejecución del script de inspección falló porque `eval_file` interpretó los `using` como sentencias del cuerpo. El ejecutor `script run` completó la inspección y los cuatro recorridos. En la sesión de prueba no se encontraron excepciones de juego en el log consultado. [Log de Play Mode](Logs/MinesweeperAudit-UnityPlay2.log)

**Pruebas manuales pendientes.** Estas pruebas exigen entrada física o render a resolución real.

| Procedimiento | Resultado esperado y motivo |
| --- | --- |
| Abrir `MainScene` en Unity 6000.3.5f2. Entrar a Play en Game View, pulsar Start y clicar una celda. Alternar el modo para colocar/quitar bandera. Abrir opciones y clicar un botón que cubra el área del tablero. Repetir en vertical 390×844 y horizontal 1920×1080. | Un clic en una celda libre es procesado una vez. Un clic en UI ejecuta su acción y no revela una celda debajo. Revisar que ninguna imagen raycastable cubra la zona jugable, que el tablero quede encuadrado y que las celdas residuales no tapen el menú al perder. La prueba programática no produce el raycast físico ni verifica los píxeles. |
| Abrir cada tema y ejecutar con el mismo tamaño de referencia 512×1024. Cambiar a 1080×2340, 1536×2048 y 1920×1080 durante Play. Clicar Pala, Bandera y Duda. Revelar una celda con número y otra vacía, abrir opciones y reiniciar. | Diseño y cámara permanecen sincronizados. HUD, tablero y rótulos quedan legibles y dentro del área segura. La marca no abre la tapa. Verificar animación, símbolo de mina, recesos y fila inferior de Forest. El batch no usa un dispositivo gráfico. |
| Cuando se elija Android o iOS, abrir un perfil de desarrollo temporal con la escena objetivo y ejecutar en un dispositivo. Tocar una celda, las herramientas y el menú, repetir con dos dedos y con orientación/recortes admitidos. | Un toque válido produce una sola acción. Los controles UI no tocan el tablero de fondo. La interfaz respeta el notch, los bordes y el tamaño de objetivos. El resultado de Game View o Device Simulator por sí solo no acredita touch en hardware. |

**Evidencia histórica.** La guía temática documenta ejecuciones anteriores de Unity, resoluciones, previews y verificación de césped. Los JSON bajo `Assets/GeneratedThemes/Sources` documentan esas revisiones. El antiguo script exploratorio `Logs/verify-themed-game.cs` todavía espera el ciclo automático Flag→Question. Los resultados nuevos de §7 usan el comportamiento actual de herramientas directas.

**Cambios incidentales.** Unity reimportó assets, regeneró ensamblados y cachés de `Library`, usó `Temp` para backups y actualizó `UserSettings/EditorUserSettings.asset`. Los logs y resultados `MinesweeperAudit-*` están en `Logs`, ignorado por Git. Se retiraron los scripts auxiliares temporales. No hubo cambios rastreados a código, escenas, prefabs, assets ni settings del proyecto. Los informes históricos no se tocaron.


## 8. Matriz de contraste con el PDF original

La numeración remite a las tres páginas del PDF. La columna de decisión registra la disposición del requisito para Minesweeper hoy.

| Requisito original | Implementación actual | Estado | Evidencia | Decisión de producto | Observaciones |
| --- | --- | --- | --- | --- | --- |
| Pág. 1 · filas, columnas y minas configurables | Campos serializados y `ConfigureBoard` | Implementada y verificada | `Board.cs:41–57`, `GameInitializer.cs:11–16,54–61`, §7 | Pendiente | Configuración de autoría y de código. Selector de jugador abierto a decisión. |
| Pág. 1 · clic/toque sobre mina termina el juego | Derrota, reloj detenido y revelado completo | Implementada y verificada | `GameController.cs:114–185`, §7 | Pendiente | Touch físico requiere prueba aparte. |
| Pág. 1 · descubrir y revelar recursivamente el área vacía | Expansión iterativa y borde numerado | Implementada y verificada | `Board.cs:132–188`, §7 | Pendiente | La cola implementa el resultado de la expansión sin recursión de llamadas. |
| Pág. 1 · modo de revelar con botón | Herramienta Pala en temas y conmutador en MainScene | Parcialmente implementada | `HUDView.cs:60–81,131–155`, §5 | Pendiente | Las dos rutas presentan controles distintos. |
| Pág. 1 · modo bandera con botón | Disponible en ambos HUD | Implementada y verificada | `HUDView.cs:131–144`, §7 | Pendiente | Botón dedicado en temas y combinado en MainScene. |
| Pág. 1 · modo duda con botón | Modelo y botón de temas | Parcialmente implementada | `CellInteractionMode.cs:1–6`, HUD temático y MainScene | Pendiente | Falta acceso en el build actual. |
| Pág. 1 · ciclo vacío → bandera → duda → vacío | Herramientas directas que alternan con vacío y permiten reemplazar | No implementada | `Cell.cs:34–48`, `GameController.cs:197–208` | Pendiente | Alternativa funcional. La secuencia es posible con varios botones por elección del jugador, sin un ciclo automático. |
| Pág. 1 · N accesible/modificable y vecindad cuadrada | Campo de Inspector y constructor con radio configurable | Descartada por decisión de producto | `GameInitializer.cs:15,34`, `Board.cs:93–119,146–188` | Confirmada | El alcance futuro conserva radio 1 para conteo y expansión. |
| Pág. 1 · SpriteRenderer por casilla, sin Tilemap | SpriteRenderer en prefab base y capas por tema | Implementada según análisis estático, sin verificación funcional | `Cell.prefab`, `CellView.cs:15–24`, `LayeredCellPresentation.cs:9–29` | Pendiente | El paquete Tilemap existe como dependencia de plantilla. |
| Pág. 2 · controles y contador en UI Canvas | Botones uGUI, contador y reloj TMP | Implementada y verificada | YAML de MainScene/HUD, `HUDView.cs:41–58` | Pendiente | El soporte del modo Duda difiere por ruta. |
| Pág. 2 · menú al inicio | MainScene arranca con menú e Inicio | Parcialmente implementada | `MainScene.unity:1874–1916`, `MainMenuView.cs:19–31` | Pendiente | Los temas abren partida directa y el menú tiene botones sin comportamiento. |
| Pág. 2 · pantalla final de victoria/derrota | Texto temático y retorno inmediato en MainScene | Parcialmente implementada | `GameManager.cs:33–40`, `AuthoredGameSession.cs:27` | Pendiente | Falta una pantalla final integrada. |
| Pág. 2 · VFX de explosión, expansión masiva o victoria | Animación por celda, profundidad y transiciones de interfaz | Parcialmente implementada | `LayeredCellPresentation.cs:125–173`, `GameController.cs:165–185` | Pendiente | Falta retroalimentación específica de los eventos de ejemplo. |
| Pág. 2 · SFX de clic, bandera, explosión y resultado | Sin pipeline de reproducción del juego | No implementada | Inventario de audio y conexiones, §5 | Pendiente | El módulo de audio DOTween es infraestructura de un tercero. |
| Pág. 2 · música de fondo | Sin clips o reproducción de música integrados | No implementada | Inventario de audio, §5 | Pendiente | Definir alcance junto con sonido. |
| Pág. 2 · guardar Wave Máximo o máxima dificultad | Sin progresión ni persistencia | No implementada | Composición en memoria, §3 y §5 | Pendiente | Requiere definir orden de dificultades y formato de récord. |
| Pág. 2 · mostrar récord en menú | Sin estado ni componente de presentación de récord | No implementada | `MainMenuView.cs:4–32`, `MainScene.unity:1874` | Pendiente | Depende de la definición y persistencia de Wave. |
| Pág. 2 · arquitectura modular, claridad, escalabilidad y SOLID | Capas, Strategy, pool, eventos y composición manual | Parcialmente implementada | §3, §10 y §11 | Pendiente | La composición temática se ejecutó con reglas compartidas. La simetría de ciclo de vida y los límites de dominio siguen abiertos. |
| Pág. 2 · ScriptableObjects para configuración y/o estados | `BoardDecorationSettings` es configuración aplicada del juego | Implementada según análisis estático, sin verificación funcional | `BoardDecorationSettings.cs:3–15`, `BoardView.cs:86–94` | Pendiente | Dificultad, datos SFX/VFX y mensajería por SO son ejemplos del PDF. Hoy la dificultad vive en el initializer y el flujo utiliza eventos directos. |
| Pág. 2 · entrega en repositorio público GitHub | Repositorio público con historial | Implementada y verificada | Consulta pública y configuración de `origin`, §2 | Pendiente | Visibilidad comprobada y rama remota comparada con HEAD. |
| Pág. 2 · ramas por funcionalidades e historial claro | Ramas de core, celda/tablero, GameController, HUD, flujo y refactors | Implementada y verificada | `git branch -avv` y `git log`, §2 y §9 | Pendiente | Evidencia de la práctica. No demuestra que toda feature haya seguido el mismo proceso. |
| Pág. 2 · Android o iOS, UI responsiva y touch | Configuración base, UI temática adaptable y filtro táctil | Parcialmente implementada | §5–7, `ProjectSettings.asset:168–195` | Pendiente | Build, dispositivo, rendimiento, orientación y eventos táctiles sin validar. |
| Págs. 2–3 · README raíz que explique ejecución | README actual orientado a plantilla, guía técnica en `docs/agents` | Parcialmente implementada | `README.md`, `docs/agents/checks.md` | Pendiente | Los pasos existen en otra ubicación. |
| Pág. 3 · README raíz con arquitectura, SOLID y SO | Mapa de arquitectura en `docs/agents`, guía de temas aparte | Parcialmente implementada | `docs/agents/architecture.md`, `Assets/GeneratedThemes/README.md` | Pendiente | Brecha de ubicación y enfoque para una entrega de producto. |
| Pág. 3 · README raíz con instrucciones para cambiar N | Campo serializado disponible y referencia técnica a proximidad | Descartada por decisión de producto | Decisión confirmada y `GameInitializer.cs:15` | Confirmada | Documentar la regla clásica cuando se aplique la decisión. |
| Pág. 3 · comentarios útiles en zonas críticas | XML de responsabilidades y comentarios de guardas, cálculo y distribución | Parcialmente implementada | `Board.cs:126–145`, `BoardViewController.cs:3–8`, `GameController.cs:175–194` | Pendiente | Comentarios de flujo vigentes conviven con TODO y descripciones desactualizadas. |
| Pág. 3 · plazo de dos semanas desde recepción | Criterio histórico de proceso | No verificable con los recursos disponibles | PDF p. 3 y fechas de commits | Pendiente | Fecha de recepción y de entrega efectiva sin acreditar. |

El evaluador senior y los pesos de la página 3 corresponden a la prueba original: 40 % código/arquitectura, 25 % Game Feel/UX, 25 % funcionalidad y 10 % documentación/Git. Se registran como criterio histórico, sin puntuación de esta auditoría.

## 9. Evolución respecto de 12-MinesweeperContrast.md

El Markdown corresponde a una lectura del remoto en `e7a43595525f8fb858d2f62fe8323b4b453ff829`, con 13 C# de juego, README anterior y sin ejecución. El contraste con HEAD se hizo mediante `git diff --name-status e7a4359 HEAD -- '*.cs'` y lectura actual. Los dos conjuntos permanecen identificables.

| Sección histórica | Qué se mantiene | Qué cambió o requiere reinterpretación |
| --- | --- | --- |
| Qué representa cada fuente | El PDF es el enunciado original. Las descripciones de repositorio son insuficientes para acreditar funcionalidades. | El README local de la raíz ahora describe una plantilla de agentes. La documentación del juego se distribuye entre `docs/agents` y la guía de temas. |
| Alcance y versión | Las conclusiones históricas se limitan al SHA remoto indicado. | HEAD es otro snapshot y el grafo coincide con el checkout actual. Se amplió la revisión a composición, prefabs, assets y configuraciones. `TimeDriver.cs` pasó a `TimerDriver.cs` por rename 100 %. |
| Arquitectura observada | Se conserva el recorrido `CellView → CellViewController → GameController → Board`, la propagación de eventos, la inyección por constructor, el driver de tiempo y el pool. | `Board` actual usa `System.Random` y dejó de importar Unity. `BoardView` delega obtención y layout a `PrefabBoardCellSource`. Se sumaron sesiones distintas, `HudView`, composiciones temáticas, estrategias y responsive layout. `GameController` aún usa Unity para logs. |
| Requisitos frente a evidencia | Persisten tamaño/minas configurables, radio N, expansión, sprites por celda y Canvas. | Límites de tamaño/minas se validan. Marca directa reemplazó el ciclo histórico. Se añadieron menú, HUD, estados de partida, feedback temático, SO de decoración y safe area. MainScene vuelve al menú al finalizar y los temas muestran texto. Audio, persistencia y experiencia en dispositivo siguen pendientes o ausentes. La matriz §8 registra las diferencias por requisito. |
| Qué extraer para Tin2 | Campos privados, PascalCase, constructores, eventos, modelo acotado, XML de intención y separación de presentación siguen visibles. | Ahora hay ejemplos concretos de composición por prefab, interfaces acotadas y presentación intercambiable. La duplicación de flujos y diferencias de formato se deben evaluar caso por caso. |
| Lo que no se normaliza ni corrige aquí | Persisten TODO y estilo heterogéneo. La auditoría conserva el proyecto. | `TestBoard` y prefabs exploratorios están versionados. Hay documentación de recorrido y pruebas históricas, pero también divergencia de serialización y nuevos problemas de navegación, ciclo de vida y paridad entre escenas. |

**Cambios concretos de clases.** El diff histórico muestra modificaciones a `Board`, `Cell`, `GameController`, `BoardViewController`, `GameInitializer`, `IBoardView`, `BoardView` y `CellView`. Añade `CellInteractionMode`, `BoardDecorationSettings`, `IBoardCellSource`, `GameManager`, `BoardSurface`, `CellPresentation`, `DecorationDistribution`, `HudView`, `HamburgerMenuView`, `MainMenuView`, `ModeButtonState` y `PrefabBoardCellSource`, además de los nueve C# temáticos descritos en §4 y `TestBoard`. El único cambio de ruta de un C# propio histórico es el rename del driver. Conservan ruta y contenido frente a esa base `CameraController`, `CellViewController`, `GameTimer` y `CellViewPool`. Parte del salto está en `0b49232`; HEAD agrega la documentación de proyecto de MIN-1.

## 10. Convenciones de programación y estándares reutilizables

| Tema | Convención observada | Criterio para Tin2 |
| --- | --- | --- |
| Nombres y archivos | PascalCase para tipos, miembros públicos y métodos. camelCase para parámetros. `_camelCase` frecuente en campos. Desajuste `HUDView.cs`/`HudView` y abreviaturas como `_txtCellInfo`. La mayoría de scripts comunes vive en namespace global y los temas en `GeneratedThemes`. | Convenciones habituales de C#. Mantener coherencia entre archivos y tipos Unity. Los límites de namespace dependen del tamaño del proyecto. |
| Propiedades y campos | Propiedades de lectura o `private set`, campos Inspector privados con `SerializeField` y `readonly` selectivo. `TestBoard.boardView` es público. | Propiedad o método para invariantes y referencias serializadas privadas como práctica reutilizable. Preferir `readonly` cuando la instancia nunca cambia. |
| Constructores y composición | Clases puras reciben dependencias o parámetros y validan entradas. Los MonoBehaviour enlazan por escena y usan `Init`, `Awake` o `Start`. | Es una combinación compatible con Unity. Mantener dueño claro de cada ciclo de vida y registrar qué se debe desconectar. |
| Formato | Predomina sangría de cuatro espacios y llaves Allman. Conviven guardas sin llaves, métodos de expresión, múltiples declaraciones o sentencias por línea y espacios sobrantes. | Las primeras son convenciones ampliamente reconocidas. Las formas compactas son elecciones del código observado. La plantilla local podría usarse como punto de partida si se adopta explícitamente. |
| Eventos | `event Action` y nombres `On...` predominan. `OnGameStateChanged` es un delegado público asignable. `OnFlagToggled` también se emite para dudas. | Reutilizar eventos acotados y simetría de altas/bajas. Nombrar según semántica y restringir quién puede invocar o sobrescribir una señal. |
| Comentarios | XML en inglés para responsabilidades y recorrido, comentarios puntuales de intención y algunos resúmenes que enumeran implementación. Hay comentarios/idioma español en código exploratorio y de menú. | XML natural en inglés ASCII para scripts de complejidad significativa y métodos con lógica que merece explicación, según preferencia de Martín. Actualizar comentarios que narran contratos obsoletos. |
| Diseño | Modelo pequeño, capas concretas y composición manual. Abstracciones útiles donde el arte, el layout y la fuente de celdas varían. Coexisten interfaces sin consumidor y adaptadores que exponen dependencias concretas. | Adoptar separaciones demostradas por uso. Grid, categorías de marca, pooling y adaptación de cámara surgen de necesidades de este juego. |

Ejemplos del checkout: [Board.cs](Assets/Scripts/Core/Board.cs#L14) · [Cell.cs](Assets/Scripts/Core/Cell.cs#L15) · [BoardViewController.cs](Assets/Scripts/Controller/BoardViewController.cs#L10) · [GameController.cs](Assets/Scripts/Controller/GameController.cs#L27) · [BoardView.cs](Assets/Scripts/View/BoardView.cs#L41) · [Plantilla EditorConfig](templates/unity-csharp.editorconfig)


## 11. Problemas, riesgos y deuda técnica

| Hallazgo | Evidencia y efecto |
| --- | --- |
| **R1 · Fin y retorno de MainScene** | `HandleGameStateChanged` alterna menú y panel sin llamar `CleanupAfterGame` ni `Shutdown`. `BoardView.OnDisable` desasocia modelos pero no desactiva las celdas del pool. Por el override de padre, sobreviven activas en otra raíz al regresar al menú. El retorno voluntario solo desconecta listeners de `GameManager` y deja partida y panel en el mismo estado. [GameManager.cs](Assets/Scripts/Manager/GameManager.cs#L33) · [BoardView.cs](Assets/Scripts/View/BoardView.cs#L112) · [MainScene.unity](Assets/Scenes/MainScene.unity#L3769) |
| **R2 · Suscripciones duplicadas de MainScene** | Cada Inicio agrega tres handlers del HUD. El fin normal solo quita el de resultado. Después de volver a iniciar, Play Mode registró dos copias en `OnRestartRequested`. Una invocación posterior puede llamar dos veces al handler. El HUD renueva sus suscripciones de vista en `Init`, pero las del manager tienen dueño y ciclo de vida distintos. [GameManager.cs](Assets/Scripts/Manager/GameManager.cs#L20) · [GameManager.cs](Assets/Scripts/Manager/GameManager.cs#L59) |
| **R3 · Identificador de tipo divergente** | MainScene conserva `::HUDView`, los temas tienen `::HudView` y el archivo se llama `HUDView.cs`. La inspección en Unity resolvió `HudView` y cargó el componente en las cuatro escenas. Se clasifica como remanente de serialización. [MainScene.unity](Assets/Scenes/MainScene.unity#L2132) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L15) |
| **R4 · Garantías del modelo fuera del recorrido normal** | `GetCell` usa índices sin validación. `Cell` expone mutadores públicos y `RevealAllCells` marca las celdas sin actualizar el contador de reveladas. En la partida normal este contador define la victoria antes de mostrar el tablero final. Un consumidor posterior puede entenderlo como total efectivamente visible. `IsInteractable` se mantiene pero la vista/controlador usan estado revelado y marca. [Board.cs](Assets/Scripts/Core/Board.cs#L121) · [Board.cs](Assets/Scripts/Core/Board.cs#L220) · [Cell.cs](Assets/Scripts/Core/Cell.cs#L23) |
| **R5 · Tamaño y coste del tablero** | Límite numérico hasta `int.MaxValue`, sin límite de producto probado. `PlaceMines` reintenta posiciones y pierde eficiencia con densidad alta. El conteo y flood fill iteran el cuadrado de N, cuyo valor solo tiene un mínimo. El pool retiene capacidad para el mayor tablero visitado. Puede importar si las dimensiones se abren a usuarios. [Board.cs](Assets/Scripts/Core/Board.cs#L41) · [Board.cs](Assets/Scripts/Core/Board.cs#L76) · [PrefabBoardCellSource.cs](Assets/Scripts/View/PrefabBoardCellSource.cs#L27) |
| **R6 · Señales y abstracciones sin contrato fuerte** | `OnGameStateChanged` público permite invocación o reemplazo externo. `OnFlagToggled` se emite para preguntas y aun cuando la marca no cambia por llamada directa. `HandleCellRevealed` está suscrito con cuerpo comentado. `IBoardView` no tiene consumidor. Son puntos de confusión en cambios de reglas, sin justificación actual para un bus genérico. [GameController.cs](Assets/Scripts/Controller/GameController.cs#L27) · [GameController.cs](Assets/Scripts/Controller/GameController.cs#L188) · [Board.cs](Assets/Scripts/Core/Board.cs#L195) |
| **R7 · Paridad de UI y formato del reloj** | MainScene carece de acceso a Duda, muestra el modo anterior por conmutador y su rama de milisegundos usa `TimeSpan.Minutes`, que vuelve a 00 a la hora. La cámara de MainScene se ajusta al iniciar. Los temas se actualizan con los cambios de pantalla. [HUDView.cs](Assets/Scripts/View/HUDView.cs#L131) · [HUDView.cs](Assets/Scripts/View/HUDView.cs#L168) · [BoardView.cs](Assets/Scripts/View/BoardView.cs#L33) |
| **R8 · Dependencia de la configuración de escena** | `GameInitializer` busca `Camera.main` y la rama de encuadre usa la cámara sin validar ese objeto. Algunos slots de sesión quedan nulos en los prefabs base a propósito y solo se completan con overrides en sus escenas. Es fácil crear una composición incompleta al reutilizarlos. [GameInitializer.cs](Assets/Scripts/Initialization/GameInitializer.cs#L39) · [CameraController.cs](Assets/Scripts/Controller/CameraController.cs#L32) |
| **R9 · Pruebas repetibles y arte heredado** | Las pruebas propias no están versionadas como suite Unity. El historial de validación temática y los scripts de Logs tienen contratos de versiones anteriores. Las herramientas de reparación escriben PNG en lugar, y las variantes coexistentes requieren trazabilidad al retirar arte. [Guía de temas](Assets/GeneratedThemes/README.md) · [ThemeAtlasSlicer.cs](Assets/GeneratedThemes/Editor/ThemeAtlasSlicer.cs#L112) |

## 12. Inventario preliminar de trabajo restante

Las prioridades sugeridas ordenan impacto y dependencia técnica. **Alta** desbloquea el recorrido principal o una decisión raíz. **Media** cubre robustez o integración. **Baja** corresponde a pulido posterior. El inventario se entrega para revisión antes de convertirlo en planificación.

| Categoría | Trabajo y estado actual | Evidencia | Impacto | Dependencias | Prioridad técnica | Aprobación de producto |
| --- | --- | --- | --- | --- | --- | --- |
| Funcionalidades incompletas | Cerrar la presentación de victoria/derrota y las acciones disponibles después del fin | §5, R1 | El jugador entiende el resultado y puede continuar | Flujo canónico y contrato de navegación | Alta | Sí, para el diseño de fin y acciones |
| Funcionalidades incompletas | Completar u ocultar opciones y créditos del menú según alcance | `MainMenuView.cs:6–31`, §5 | El menú deja de presentar affordances inertes | Qué pantallas tendrá la versión | Media | Sí |
| Funcionalidades no implementadas | Activar configuración de dificultad, progresión o récord solo si se seleccionan | §5, PDF págs. 1–2 | Define rejugabilidad y posibles métricas | Regla de dificultad, UI y persistencia | Media | Sí |
| Funcionalidades no implementadas | Exponer skins desde el flujo publicado si entran en el alcance | §5–6 | Permite usar los tres temas desde el juego | Decisión de rutas, build y selección | Media | Sí |
| Errores funcionales | Corregir retorno, celdas que quedan activas y acumulación de listeners en la ruta principal | R1–R2 | Evita estado residual y recomposiciones múltiples | Contrato de salida y repros de §7 | Alta | Decidir UX de retorno. La limpieza técnica puede seguir ese contrato. |
| Errores funcionales | Revisar formato de minutos al superar una hora y cierre del panel al reiniciar | R7, `GameManager.cs:43–47` | Coherencia de HUD y estado de menú | Formato de tiempo y política de panel | Baja | Solo si se cambia el formato o la interacción |
| Deuda técnica | Aplicar conteo y expansión clásicos y eliminar la configuración N en los puntos que corresponda | §5, §8, R5 | Alinea el código y los assets con la regla ya aprobada | Pruebas de bordes, diagonales, expansión y serialización | Alta | Decisión ya confirmada |
| Deuda técnica | Revisar miembros sin uso, eventos con alcance ambiguo y overrides obsoletos | R3, R4, R6, §6 | Reduce estados duplicados y diagnósticos ambiguos | Verificar consumidores y escenas antes de cambiar | Media | Técnica si se preserva el flujo |
| Problemas arquitectónicos | Definir un dueño de entrada y salida de sesión para cada ruta que se conserve | §3, R1–R2, R8 | Hace simétricas las transiciones y aporta paridad | Selección de ruta publicada y UX de fin | Alta | Sí para la ruta, técnica para la implementación |
| Mejoras de experiencia de usuario | Decidir herramientas, contador negativo, primer clic y comportamiento de opciones | §5, R7 | Impacta legibilidad, consistencia y frustración | Reglas de interacción y plataforma | Media | Sí |
| Mejoras visuales y de Game Feel | Diseñar efectos de resultado, marcar/revelar y decidir audio/música | §5, §8 | Retroalimentación de acciones y finales | Alcance audiovisual y arte elegido | Media | Sí |
| Pruebas pendientes | Suite pequeña del modelo y recorridos Unity para fin, reinicio y retorno repetido | §7, R1–R2, R9 | Permite detectar regresiones de dominio y bindings | Flujos y reglas aceptados | Alta | Técnica |
| Pruebas pendientes | Probar puntero real, touch, proporciones, notch y tamaño extremo dentro de los perfiles elegidos | §5–7, R5 | Detecta raycasts, layout, legibilidad y rendimiento | Plataformas y límites de entrada | Alta si móvil es objetivo | Sí, para las plataformas |
| Preparación para publicación | Resolver escenas/perfiles del build, metadatos, documentación de jugador y smoke test del player | §6 y §8 | Hace que el producto se pueda ejecutar y entregar | Ruta canónica, identidad y plataforma | Alta tras decisión | Sí |
| Decisiones pendientes del responsable del producto | Aprobar objetivo mínimo y orden de entrega | §13 | Evita trasladar requisitos históricos automáticamente | Revisión del diagnóstico | Alta | Sí |

## 13. Decisiones pendientes del responsable del producto

1. Qué ruta entra en la versión objetivo y cómo se accede a los temas. Definir si se conserva el menú de MainScene, se integra con una escena temática o se elige otro flujo.
2. Qué debe mostrar el final, durante cuánto tiempo y qué hacen Reiniciar, Volver y Ajustes. Definir si abrir opciones pausa el tiempo.
3. Qué configuración controla el jugador. Elegir tamaños, densidades, dificultad o progresión, y decidir si existe Wave Máximo, récord por tiempo o persistencia de preferencias.
4. Qué reglas UX completan la vecindad clásica ya confirmada. Decidir primer clic seguro, ciclo o herramientas independientes, disponibilidad de Duda, límite de banderas, atajos y accesibilidad de entrada.
5. Qué plataformas, orientación y resoluciones deben soportarse. Acordar el alcance de mouse, teclado y touch.
6. Cuánto audio, VFX, identidad, accesibilidad y documentación se necesita para publicar. Revisar los criterios históricos caso por caso.

## 14. Limitaciones de la auditoría

- La comparación remota se verificó por el conector de GitHub al momento de la auditoría, tras un fallo de conectividad de la consulta directa. Las conclusiones se refieren al commit registrado.
- La revisión de arte y configuración se centra en dependencias, composición, serialización y mecanismos del juego. Los informes temáticos históricos respaldan su fecha y sus casos, con los límites anotados en §7.
- La compilación del Editor y el manejo programático de botones no equivalen a una prueba de dispositivo, un build firmado, un análisis de rendimiento ni una revisión visual de resolución real.
- Se extrajo el texto de las tres páginas del PDF para identificar requisitos. Los criterios técnicos se evaluaron respecto de este commit y se conservó la disposición futura de producto para su responsable.

## 15. Conclusiones

El modelo, los controles y el sistema de temas ofrecen una base para decidir el alcance sin duplicar reglas. Las pruebas dirigidas mostraron que los cuatro recorridos alcanzan victoria y derrota. La prioridad técnica es resolver los defectos de resultado, retorno y reinicio de la ruta que hoy se publica. Esa decisión determina qué HUD, cámaras y temas deberán cumplir la misma experiencia. La vecindad clásica ya tiene una regla de producto confirmada. Progresión, persistencia, audio y plataforma conservan su condición de decisiones abiertas.

El informe es el único entregable. Para retirar la auditoría del checkout basta con retirar este Markdown. La evidencia local de Unity permanece en directorios ignorados indicados en §7.

