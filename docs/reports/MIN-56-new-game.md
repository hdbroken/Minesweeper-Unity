# MIN-56 · New Game y tema predeterminado

## Aprobación de concepto

**Revisó Codex el 1 de diciembre de 2026.** Se comparó la Imagen #5, «Configuración de Minesweeper en Tierras Místicas», con el kit de MIN-55. Se aprobó conservar su orden de lectura, con dificultad, controles de Custom cuando aplica, tema ilustrado y Start fijo. Se adaptaron las cifras de los presets a las reglas del juego y se eligió un carrusel horizontal para incorporar más temas. La selección conserva el acento dorado del kit y Start reutiliza la pieza de acción principal de MIN-55.

## Aprobación de recursos

**Revisó Codex el 1 de diciembre de 2026.** Se reutilizaron los fondos independientes de Beach, Forest y Space, el marco y la acción principal de MIN-55 y Liberation Sans SDF para las etiquetas. Las miniaturas conservan la proporción mediante un recorte independiente. El tinte de selección se aplica al marco. El icono nuevo [ThemeShuffle.png](../../Assets/Sprites/ThemeShuffle.png) es un PNG RGBA de 128 × 96, importado en Unity como Sprite único, con filtro bilineal y sin compresión ni mipmaps. Sustituye el interrogante de la primera revisión.


## Aprobación en Unity

**Revisó Codex el 1 de diciembre de 2026 en Unity 6000.3.5f2.** La revisión usó la escena guardada y perfiles aislados, sobre la base `a3bfcbe`. En las capturas finales de 390 × 844 y 320 × 568, Start permanece visible y el estado seleccionado se distingue por el marco dorado. El desplazamiento muestra una cuarta entrada elegible agregada desde el catálogo de prueba. Los nombres que exceden dos líneas se abrevian con puntos suspensivos. Custom muestra campos independientes. Con 6 × 12 y 22 minas se lee el límite de 21 y Start queda deshabilitado. El catálogo vacío muestra el error junto a Start.

Las capturas locales están en `Logs/MIN-56`. La serie incluye `01-original-three.png`, `02-scrolled-long-label.png`, `03-start-of-carousel.png`, `04-empty.png`, `05-random-selected.png` y `06-custom-density.png`.

Pasaron **75 de 75 pruebas dirigidas**. Cubren los presets y los límites de Custom, preferencias anteriores y Random, un guardado cuyo tema falta, catálogo vacío con partida pendiente, persistencia del ID resuelto, Continue con la semilla original, Play Again con el mismo tema y los diseños del tablero fijados por semilla. Informe local `Logs/Scrum-verify-1974b2c32e9449f5b06bbad093f73559.xml`.

## Entrega y reversión

[MainScene.unity](../../Assets/Scenes/MainScene.unity) contiene el carrusel y sus tarjetas guardadas. [MainMenuView.cs](../../Assets/Scripts/View/MainMenuView.cs) conecta el catálogo y la validación. [SettingsView.cs](../../Assets/Scripts/View/SettingsView.cs) gestiona la preferencia. [MatchNavigation.cs](../../Assets/Scripts/Manager/MatchNavigation.cs) resuelve el ID al confirmar Start y conserva el flujo de reemplazo de partidas.

Para revertir, usar el flujo Git del proyecto sobre el commit de MIN-56. Antes de volver a una versión anterior, seleccionar un tema fijo en Settings conserva una preferencia que esa versión puede leer.
