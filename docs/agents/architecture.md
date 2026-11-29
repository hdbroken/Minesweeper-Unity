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
