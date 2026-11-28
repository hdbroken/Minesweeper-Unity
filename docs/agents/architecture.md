# Arquitectura de Minesweeper

| Si cambia… | Empezar por… |
| --- | --- |
| Minas, proximidad, expansión de celdas vacías y marcas | [Board](../../Assets/Scripts/Core/Board.cs) y [Cell](../../Assets/Scripts/Core/Cell.cs) |
| Flujo de partida, modos de interacción, reloj y resultado | [GameController](../../Assets/Scripts/Controller/GameController.cs), [GameTimer](../../Assets/Scripts/Core/GameTimer.cs) y [TimerDriver](../../Assets/Scripts/Initialization/TimerDriver.cs) |
| Inicio y configuración de una partida | [GameInitializer](../../Assets/Scripts/Initialization/GameInitializer.cs). El menú de MainScene usa [GameManager](../../Assets/Scripts/Manager/GameManager.cs). Las escenas temáticas usan [AuthoredGameSession](../../Assets/GeneratedThemes/Runtime/AuthoredGameSession.cs). |
| Entrada de celda y actualizaciones de tablero/HUD | [CellView](../../Assets/Scripts/View/CellView.cs) recibe la interacción y [CellViewController](../../Assets/Scripts/Controller/CellViewController.cs) la delega a GameController. [BoardViewController](../../Assets/Scripts/Controller/BoardViewController.cs) expone los cambios a [BoardView](../../Assets/Scripts/View/BoardView.cs) y [HudView](../../Assets/Scripts/View/HUDView.cs). |
| Cuadrícula y reutilización de celdas | [PrefabBoardCellSource](../../Assets/Scripts/View/PrefabBoardCellSource.cs) y [CellViewPool](../../Assets/Scripts/View/CellViewPool.cs). Los tableros temáticos reutilizan la cuadrícula guardada cuando coincide con el tamaño configurado. |
| Sprites de celda, animaciones, decoración y encuadre del tema | [LayeredCellPresentation](../../Assets/GeneratedThemes/Runtime/LayeredCellPresentation.cs), [BoardDecorationSettings](../../Assets/Settings/BoardDecorationSettings.asset) y [ResponsiveGamePanel](../../Assets/GeneratedThemes/Runtime/ResponsiveGamePanel.cs). La [guía de temas](../../Assets/GeneratedThemes/README.md) ubica prefabs, atlas, materiales y herramientas de Editor. |

GameInitializer crea Board, GameTimer y GameController, conecta TimerDriver e inicializa BoardView y HudView. Al reiniciar libera la vista y las suscripciones de la partida previa. Board distribuye las minas al construirse, así que el primer clic puede tocar una mina. GameController decide la victoria cuando se revelan todas las celdas seguras y la derrota cuando se revela una mina.

Board cuenta las minas de cada celda segura en sus hasta ocho vecinas inmediatas, incluidas las diagonales. Al revelar una celda vacía, usa la misma vecindad para recorrer las celdas vacías conectadas y revelar las numeradas del borde sin seguir a través de ellas. La expansión respeta las minas, las banderas y las dudas.

Las pruebas del modelo se ejecutan en Unity Test Runner (EditMode → BoardTests) o con `unity test . --mode EditMode --filter BoardTests`.

Las referencias de cámaras, HUD y sesión se editan en escenas y prefabs. Para un cambio de apariencia, comprobar primero el prefab del tema y mantener la lógica compartida de Board y GameController.
